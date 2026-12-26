// Виджет reCAPTCHA v2 для статических SSR-страниц IdPortal: <join-recaptcha data-sitekey="...">
// внутри формы. Пока капча не пройдена, кнопки отправки формы заблокированы: иначе сервер ответит
// ошибкой капчи, а не попросит её пройти.
//
// Почему веб-компонент, а не <script> на странице. При enhanced navigation (blazor.web.js) Blazor
// подменяет DOM страницы, но не исполняет <script> из её разметки: виджет не рисовался, колбэки
// не определялись, кнопка не блокировалась. Custom element оживает сам, когда Blazor вставляет его
// в DOM, — при полной загрузке, переходе по ссылке и возврате назад одинаково. Модуль подключён
// в App.razor и живёт всю сессию страницы; api.js Google грузится лениво, один раз, когда виджет
// впервые понадобился, и рисует виджет явно (render=explicit).

const API_ONLOAD = 'joinReCaptchaApiLoaded';
const API_URL = `https://www.google.com/recaptcha/api.js?render=explicit&onload=${API_ONLOAD}`;

let apiPromise = null;

function loadApi() {
    apiPromise ??= new Promise((resolve, reject) => {
        window[API_ONLOAD] = () => resolve(window.grecaptcha);
        const script = document.createElement('script');
        script.src = API_URL;
        script.async = true;
        script.onerror = () => {
            apiPromise = null; // Следующий виджет попробует загрузить ещё раз
            script.remove();
            reject(new Error('Не удалось загрузить reCAPTCHA'));
        };
        document.head.appendChild(script);
    });
    return apiPromise;
}

class JoinRecaptcha extends HTMLElement {
    connectedCallback() {
        // Не сразу: при enhanced navigation Blazor вставляет элемент посреди синхронизации DOM — кнопки
        // формы может ещё не быть, а уже существующей Blazor потом вернёт атрибуты из ответа сервера
        // и снимет disabled. Синхронизация синхронная, поэтому микрозадача выполнится после неё.
        queueMicrotask(() => this.refresh());
    }

    // Рисует виджет, если его нет, и выставляет кнопкам состояние. Вызывается и после enhanced
    // navigation на эту же страницу: тогда элемент остаётся в DOM, но Blazor приводит его содержимое
    // и атрибуты кнопок к ответу сервера — виджет пропадает, disabled снимается.
    refresh() {
        if (!this.isConnected) {
            return;
        }
        if (!this.widget?.isConnected) {
            this.passed = false;
            this.widget = document.createElement('div');
            this.replaceChildren(this.widget);
            const widget = this.widget;
            loadApi().then(grecaptcha => {
                // Пока грузился api.js, Blazor мог убрать элемент или виджет со страницы
                if (widget !== this.widget || !widget.isConnected) {
                    return;
                }
                grecaptcha.render(widget, {
                    sitekey: this.dataset.sitekey,
                    callback: () => this.setPassed(true),
                    'expired-callback': () => this.setPassed(false),
                });
            }, error => {
                console.error(error);
                // Следующий refresh (enhanced navigation) попробует нарисовать виджет заново
                if (widget === this.widget) {
                    this.widget = null;
                }
            });
        }
        this.applySubmitState();
    }

    setPassed(passed) {
        this.passed = passed;
        this.applySubmitState();
    }

    applySubmitState() {
        const form = this.closest('form');
        if (!form) {
            return;
        }
        for (const button of form.querySelectorAll('[type=submit]')) {
            button.disabled = !this.passed;
        }
    }
}

window.Blazor?.addEventListener('enhancedload', () => {
    for (const captcha of document.querySelectorAll('join-recaptcha')) {
        captcha.refresh?.();
    }
});

if (!customElements.get('join-recaptcha')) {
    customElements.define('join-recaptcha', JoinRecaptcha);
}
