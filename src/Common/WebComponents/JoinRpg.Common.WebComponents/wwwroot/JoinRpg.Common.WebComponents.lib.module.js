// Подсказки компонента JoinTooltip.razor, раскрытие JoinCollapsePanel.razor по якорю, закрытие меню
// (JoinDropdownButton.razor и его обёрток JoinDotsMenu.razor и JoinTypedDropdownButton.razor) и списков
// JoinTypedSelector.razor по клику мимо и по Esc, поиск в статических JoinTypedSelector, открытие и закрытие
// окон JoinDialog.razor без интерактивности, крестик JoinSiteBanner.razor, клик по JoinButton.razor, уехавшей
// из-под курсора, измерение текста в JoinCollapsibleText.razor, вкладки JoinTabs.razor.
//
// Это JS-инициализатор Blazor: имя файла обязано совпадать с PackageId библиотеки, а сам файл
// лежать в её wwwroot. Blazor импортирует такой модуль сам — и в Blazor Web App (Portal, IdPortal),
// и в standalone WebAssembly (каталог компонентов), — но только когда стартует интерактивный рантайм.
// На страницах Portal из одних статических компонентов он не стартует, поэтому layout'ы Portal
// подключают модуль ещё и тегом (Views/Shared/Layout/_WebComponentsScriptPartial.cshtml).
//
// Почему вообще нужен скрипт. Подсказка объявлена как popover, то есть браузер рисует её в top layer:
// там её не обрезают предки с overflow: hidden (шапка и левая колонка сетки расписания) и не перебивает
// чужой z-index. Но показать popover можно только из JS (showPopover), а координаты в top layer
// считаются от окна — отсюда getBoundingClientRect и выставление left/top.
//
// Слушатели навешиваются на document один раз, поэтому Blazor-острова, отрисованные позже,
// работают без дополнительной регистрации. Исключение — JoinCollapsibleText, см. в конце файла.

const CONTAINER_SELECTOR = '.join-tooltip';
const TOOLTIP_SELECTOR = ':scope > .join-tooltip__popup';

const GAP = 5; // Отступ подсказки от цели
const EDGE = 4; // Минимальный отступ подсказки от края окна
const SHOW_DELAY = 100; // Чтобы подсказки не мигали, когда курсор просто проезжает мимо

const OPPOSITE_PLACEMENT = { bottom: 'top', top: 'bottom', left: 'right', right: 'left' };

// Контейнер, для которого подсказка показана или вот-вот покажется (отложена по таймеру).
let activeContainer = null;
let shownTooltip = null;
let showTimer = null;

function clamp(value, min, max) {
    return max < min ? min : Math.max(min, Math.min(value, max));
}

function coordsFor(placement, target, size) {
    switch (placement) {
        case 'top':
            return { left: target.left + target.width / 2 - size.width / 2, top: target.top - GAP - size.height };
        case 'left':
            return { left: target.left - GAP - size.width, top: target.top + target.height / 2 - size.height / 2 };
        case 'right':
            return { left: target.right + GAP, top: target.top + target.height / 2 - size.height / 2 };
        default:
            return { left: target.left + target.width / 2 - size.width / 2, top: target.bottom + GAP };
    }
}

// Проверяем только ту ось, по которой подсказка отодвинута от цели: по второй оси подсказку
// всё равно можно подвинуть вдоль цели, не меняя сторону.
function fitsOnPlacementAxis(placement, coords, size, viewWidth, viewHeight) {
    return placement === 'top' || placement === 'bottom'
        ? coords.top >= EDGE && coords.top + size.height <= viewHeight - EDGE
        : coords.left >= EDGE && coords.left + size.width <= viewWidth - EDGE;
}

function place(tooltip, container) {
    // Сначала снимаем прошлые координаты, иначе подсказка у края окна измерится уже перенесённой.
    tooltip.style.left = '0px';
    tooltip.style.top = '0px';

    const target = container.getBoundingClientRect();
    const size = tooltip.getBoundingClientRect();
    const viewWidth = document.documentElement.clientWidth;
    const viewHeight = document.documentElement.clientHeight;

    let placement = container.dataset.joinTooltipPlacement || 'bottom';
    let coords = coordsFor(placement, target, size);

    if (!fitsOnPlacementAxis(placement, coords, size, viewWidth, viewHeight)) {
        const opposite = OPPOSITE_PLACEMENT[placement] || 'top';
        const oppositeCoords = coordsFor(opposite, target, size);
        if (fitsOnPlacementAxis(opposite, oppositeCoords, size, viewWidth, viewHeight)) {
            placement = opposite;
            coords = oppositeCoords;
        }
    }

    tooltip.style.left = clamp(coords.left, EDGE, viewWidth - EDGE - size.width) + 'px';
    tooltip.style.top = clamp(coords.top, EDGE, viewHeight - EDGE - size.height) + 'px';
}

function hide() {
    clearTimeout(showTimer);
    showTimer = null;
    activeContainer = null;

    if (shownTooltip === null) {
        return;
    }

    const tooltip = shownTooltip;
    shownTooltip = null;
    window.removeEventListener('scroll', hide, true);
    window.removeEventListener('resize', hide);

    try {
        tooltip.hidePopover();
    } catch {
        // Подсказку уже убрали из DOM вместе с островом — скрывать нечего.
    }
}

function show(container) {
    const tooltip = container.querySelector(TOOLTIP_SELECTOR);
    if (tooltip === null) {
        return;
    }

    try {
        tooltip.showPopover();
    } catch {
        return; // Браузер без Popover API: подсказки не будет, остальная страница работает.
    }

    shownTooltip = tooltip;
    place(tooltip, container);

    // Подсказка стоит в координатах окна, при прокрутке она бы отъехала от цели.
    window.addEventListener('scroll', hide, true);
    window.addEventListener('resize', hide);
}

function requestShow(target) {
    // Подсказка кнопки меню лежит внутри её <summary>: фокус и курсор на отступах кнопки приходят
    // на сам <summary>, а не в цель подсказки.
    const container = target instanceof Element
        ? target.closest(CONTAINER_SELECTOR)
            ?? (target.matches(TOOLTIP_HOST_SELECTOR) ? target.querySelector(`:scope > ${CONTAINER_SELECTOR}`) : null)
        : null;

    if (container === activeContainer) {
        return; // Курсор просто ходит внутри цели, подсказка уже показана или уже запланирована.
    }

    hide();

    if (container !== null) {
        activeContainer = container;
        showTimer = setTimeout(() => show(container), SHOW_DELAY);
    }
}

document.addEventListener('pointerover', event => requestShow(event.target));
document.addEventListener('focusin', event => requestShow(event.target));
document.addEventListener('focusout', hide);
document.addEventListener('pointerleave', hide);
document.addEventListener('keydown', event => {
    if (event.key === 'Escape') {
        hide();
    }
});

// Подсказка с клавиатуры. Показывается она по focusin внутри цели, но если в цели нет фокусируемого
// элемента (текст, иконка, бейдж, неактивная кнопка), табом на цель не попасть. Такой цели ставим
// tabindex="0" — и снимаем, когда фокусируемое содержимое появилось (кнопка стала активной), чтобы
// не было лишней остановки в порядке табуляции. Фокусируемым элементам внутри цели вешаем
// aria-describedby на подсказку: у самой цели-обёртки он диктору не слышен, пока фокус на кнопке внутри.
// Исключение — кнопка меню JoinDropdownButton: подсказка внутри её <summary>, описание — у него.
// Острова дорисовываются и меняют содержимое позже, поэтому следим за DOM.

const TARGET_SELECTOR = '.join-tooltip > .join-tooltip__target';
const FOCUSABLE_SELECTOR = [
    'a[href]', 'area[href]', 'summary', 'iframe',
    'button:not(:disabled)', 'select:not(:disabled)', 'textarea:not(:disabled)',
    'input:not(:disabled):not([type="hidden"])',
    '[contenteditable]:not([contenteditable="false"])',
    '[tabindex]',
].map(selector => `${selector}:not([tabindex="-1"])`).join(', ');
// Кнопка меню JoinDropdownButton: подсказка лежит прямо в её <summary>, фокус получает сам <summary>.
const TOOLTIP_HOST_SELECTOR = 'details.join-dropdown-button > summary';
// Отличает tabindex, поставленный этим скриптом, от tabindex, который задал сам потребитель.
const OWN_TABINDEX_ATTRIBUTE = 'data-join-tooltip-tabindex';

function syncTooltipTarget(target) {
    // Подсказка кнопки меню JoinDropdownButton лежит прямо в её <summary>. Пока кнопка активна, фокус
    // получает <summary>: своя остановка у цели была бы лишней, описание вешаем на него. У неактивной
    // кнопки (tabindex="-1") — обычный путь: цель получает tabindex, и объяснение доступно с клавиатуры.
    const host = target.parentElement?.parentElement;
    if (host?.matches(TOOLTIP_HOST_SELECTOR)) {
        const popupId = target.getAttribute('aria-describedby');
        const popup = popupId ? document.getElementById(popupId) : null;
        // У кнопки без текста подсказка уже стала её именем (aria-label) — описание повторило бы его.
        const describes = popup !== null && host.getAttribute('aria-label') !== popup.textContent.trim();
        const active = host.matches(FOCUSABLE_SELECTOR);
        if (active && describes) {
            host.setAttribute('aria-describedby', popupId);
        } else {
            host.removeAttribute('aria-describedby');
        }
        if (active) {
            if (target.hasAttribute(OWN_TABINDEX_ATTRIBUTE)) {
                target.removeAttribute(OWN_TABINDEX_ATTRIBUTE);
                target.removeAttribute('tabindex');
            }
            return;
        }
    }

    const focusables = target.querySelectorAll(FOCUSABLE_SELECTOR);
    if (focusables.length === 0) {
        if (!target.hasAttribute('tabindex')) {
            target.setAttribute(OWN_TABINDEX_ATTRIBUTE, '');
            target.tabIndex = 0;
        }
        return;
    }

    if (target.hasAttribute(OWN_TABINDEX_ATTRIBUTE)) {
        target.removeAttribute(OWN_TABINDEX_ATTRIBUTE);
        target.removeAttribute('tabindex');
    }

    const popupId = target.getAttribute('aria-describedby');
    if (popupId) {
        focusables.forEach(element => {
            if (!element.hasAttribute('aria-describedby')) {
                element.setAttribute('aria-describedby', popupId);
            }
        });
    }
}

// Подсказка может лежать в цели другой подсказки (бейдж с Title внутри цели). Фокусируемость внешней
// цели зависит от tabindex внутренней, поэтому внутренние синхронизируем первыми — в обратном порядке документа.
function syncTooltipTargets(targets) {
    [...targets]
        .sort((a, b) => a.compareDocumentPosition(b) & Node.DOCUMENT_POSITION_FOLLOWING ? 1 : -1)
        .forEach(syncTooltipTarget);
}

syncTooltipTargets(document.querySelectorAll(TARGET_SELECTOR));

new MutationObserver(mutations => {
    const targets = new Set();
    for (const mutation of mutations) {
        // Изменилось содержимое уже существующей цели (или атрибут элемента в ней) — и всех целей вокруг неё.
        const changed = mutation.target instanceof Element ? mutation.target : mutation.target.parentElement;
        for (let enclosing = changed?.closest(TARGET_SELECTOR); enclosing; enclosing = enclosing.parentElement?.closest(TARGET_SELECTOR)) {
            targets.add(enclosing);
        }
        // Атрибут сменился у предка целей: <fieldset disabled> отключает кнопки во всех подсказках внутри.
        if (mutation.type === 'attributes') {
            changed.querySelectorAll(TARGET_SELECTOR).forEach(target => targets.add(target));
        }
        // Появились новые подсказки.
        mutation.addedNodes.forEach(node => {
            if (node instanceof Element) {
                if (node.matches(TARGET_SELECTOR)) {
                    targets.add(node);
                }
                node.querySelectorAll(TARGET_SELECTOR).forEach(target => targets.add(target));
            }
        });
    }
    // Повторная синхронизация ничего не меняет, поэтому собственные правки tabindex наблюдатель не зациклят.
    syncTooltipTargets(targets);
}).observe(document.documentElement, {
    childList: true,
    subtree: true,
    attributes: true,
    attributeFilter: ['disabled', 'href', 'tabindex', 'contenteditable', 'aria-label'],
});

// Сворачиваемые панели JoinCollapsePanel.razor: ссылка с якорем на панель её раскрывает.
// Браузер сам прокручивает к <details>, но открывать его по якорю на сам элемент не обязан.

// Панели в WebAssembly-островах без prerender появляются в DOM позже, чем выполняется модуль, —
// тогда ждём появления элемента с этим id.
let pendingHashObserver = null;

function openPanelFromHash() {
    pendingHashObserver?.disconnect();
    pendingHashObserver = null;

    const id = decodeHash(location.hash.slice(1));
    if (id === '' || openPanel(id)) {
        return;
    }

    pendingHashObserver = new MutationObserver(() => {
        if (openPanel(id)) {
            pendingHashObserver.disconnect();
            pendingHashObserver = null;
        }
    });
    pendingHashObserver.observe(document.documentElement, { childList: true, subtree: true });
}

// Возвращает true, когда элемент с id нашёлся (панель он или нет) — дальше ждать нечего.
function openPanel(id) {
    const target = document.getElementById(id);
    if (target === null) {
        return false;
    }
    if (target instanceof HTMLDetailsElement) {
        target.open = true;
        keepInView(target);
    }
    return true;
}

// Браузер прокручивает к якорю, пока панель ещё свёрнута или её нет, а острова догружают содержимое
// позже — страница растёт, и панель остаётся внизу окна. Поэтому держим её у верха окна, пока растёт
// страница, но не дольше FOLLOW_MS и не после того, как пользователь сам взялся листать.
const FOLLOW_MS = 5000;
const USER_SCROLL_EVENTS = ['wheel', 'touchstart', 'keydown', 'pointerdown'];
let stopKeepingInView = null;

function keepInView(target) {
    stopKeepingInView?.();
    target.scrollIntoView();

    const resizeObserver = new ResizeObserver(() => target.scrollIntoView());
    resizeObserver.observe(document.documentElement);
    const timer = setTimeout(stop, FOLLOW_MS);
    USER_SCROLL_EVENTS.forEach(type => window.addEventListener(type, stop, { capture: true, passive: true }));

    function stop() {
        resizeObserver.disconnect();
        clearTimeout(timer);
        USER_SCROLL_EVENTS.forEach(type => window.removeEventListener(type, stop, { capture: true }));
        stopKeepingInView = null;
    }
    stopKeepingInView = stop;
}

// Битый якорь (#50%) не должен ронять модуль: он ещё и JS-инициализатор Blazor, и исключение
// при его выполнении не даёт стартовать WebAssembly-островам на странице.
function decodeHash(hash) {
    try {
        return decodeURIComponent(hash);
    } catch {
        return hash;
    }
}

openPanelFromHash();
window.addEventListener('hashchange', openPanelFromHash);

// Кнопка «Отмена» внутри статической формы в теле панели (data-join-collapse-close) сворачивает
// панель: у статического рендеринга нет обработчиков Blazor, а @onclick на JoinButton там не сработает.
// Панель — JoinCollapsePanel (details спрятан в заголовке, тело — сосед) или любой голый <details>
// с формой внутри (например, AddCommentToggle обсуждений).
document.addEventListener('click', event => {
    const button = event.target instanceof Element ? event.target.closest('[data-join-collapse-close]') : null;
    // details первым: если голый <details> когда-нибудь окажется в теле панели, закроется ближайший блок.
    const toggle = button?.closest('details')
        ?? button?.closest('.join-collapse-panel')?.querySelector(':scope > .join-collapse-panel__heading > .join-collapse-panel__toggle');
    if (toggle) {
        toggle.open = false;
        // Кнопка ушла в свёрнутое тело — возвращаем фокус на заголовок панели, а не на body.
        toggle.querySelector(':scope > summary')?.focus();
    }
});

// Меню (JoinDropdownButton.razor и его обёртки JoinDotsMenu.razor и JoinTypedDropdownButton.razor) и
// выпадающие списки JoinTypedSelector.razor: открывает и закрывает их браузер (<details>), а здесь —
// только закрытие по клику мимо и по Esc, как привыкли у выпадающих меню.
// Открытое меню одно: клик по другому закрывает прежнее. Атрибут open Blazor не рендерит,
// поэтому трогать его можно и в интерактивных островах.

const POPUP_SELECTOR = 'details.join-dropdown-button, details.join-typed-selector';
const OPEN_POPUP_SELECTOR = 'details.join-dropdown-button[open], details.join-typed-selector[open]';

function closePopups(except) {
    document.querySelectorAll(OPEN_POPUP_SELECTOR).forEach(popup => {
        if (popup !== except) {
            popup.open = false;
        }
    });
}

document.addEventListener('click', event => {
    const target = event.target instanceof Element ? event.target : null;
    // Клик по пункту меню тоже закрывает меню: пункт может и не уводить со страницы (скачивание, новая вкладка).
    // У списка клик внутри панели не закрывает: в нём ищут и отмечают несколько пунктов.
    // Отключённый пункт (aria-disabled) ничего не делает — и меню не закрывает.
    const keepOpen = target?.closest('.join-dropdown-button__menu a:not([aria-disabled="true"]), .join-dropdown-button__menu button')
        ? null
        : target?.closest(POPUP_SELECTOR);
    closePopups(keepOpen ?? null);
});
document.addEventListener('keydown', event => {
    if (event.key !== 'Escape' || document.querySelector(OPEN_POPUP_SELECTOR) === null) {
        return;
    }
    // Внутри модального <dialog> Esc иначе закроет заодно и диалог (JoinMoveControl в JoinDialog).
    event.preventDefault();
    // Фокус внутри закрываемого меню иначе уходит на body, и Tab начинает обход с начала страницы.
    const focused = document.activeElement?.closest(OPEN_POPUP_SELECTOR);
    closePopups(null);
    focused?.querySelector(':scope > summary')?.focus();
});
// Ушли Tab'ом из меню — закрываем, иначе оно висит поверх страницы.
// Фокус, ушедший на предка меню, — не уход: в модальном <dialog> нажатие на текст пункта (не на саму галочку)
// отдаёт фокус самому диалогу. Закрой мы меню на этом mousedown, клик попал бы уже мимо пункта, и выбрать
// можно было бы только точным попаданием в галочку (JoinMoveControl в JoinDialog).
document.addEventListener('focusout', event => {
    const popup = event.target instanceof Element ? event.target.closest(OPEN_POPUP_SELECTOR) : null;
    const next = event.relatedTarget;
    if (popup && next instanceof Node && !popup.contains(next) && !next.contains(popup)) {
        popup.open = false;
    }
});

// JoinTypedSelector.razor. В интерактивном режиме поиск и текст на кнопке ведёт C#. В статическом
// (data-join-typed-selector-static) Blazor в браузере не исполняется — это делают слушатели ниже, а строку
// поиска каждого пункта (data-search) уже нормализовал сервер.

const SELECT_SELECTOR = 'details.join-typed-selector';

// Внутри отключённого <fieldset> (панель настроек без права) пункты отключает сам браузер, а <summary> — нет,
// и список раскрывался бы. Так же гасим неактивный список (JoinTypedSelector.Disabled → aria-disabled)
// и неактивную кнопку меню (JoinDropdownButton.Disabled → aria-disabled).
// Enter и пробел на <summary> тоже приходят сюда кликом.
const POPUP_SUMMARY_SELECTOR = 'details.join-typed-selector > summary, details.join-dropdown-button > summary';

document.addEventListener('click', event => {
    const summary = event.target instanceof Element ? event.target.closest(POPUP_SUMMARY_SELECTOR) : null;
    if (summary?.closest('fieldset:disabled') || summary?.getAttribute('aria-disabled') === 'true') {
        event.preventDefault();
    }
}, true);

// У нижнего края окна панель списка раскрывается вверх, если снизу ей не хватает места, а сверху его больше
// (как dropupAuto у bootstrap-select, #5899). Меряем при каждом открытии: страницу между открытиями прокручивают.
// Место считаем по окну: прокручиваемый контейнер с overflow (тело диалога) панель всё равно может обрезать.
// Модификатор ставим на панель, а не на корень: класс панели в разметке постоянный, и перерисовка острова
// его не перезапишет. toggle не всплывает — ловим на погружении.
const SELECT_PANEL_SELECTOR = ':scope > .join-typed-selector__panel';
const SELECT_PANEL_UP_CLASS = 'join-typed-selector__panel--up';
const SELECT_PANEL_SHIFT_VAR = '--join-typed-selector-panel-shift';
const SELECT_PANEL_EDGE_GAP = 4;

document.addEventListener('toggle', event => {
    if (event.target instanceof HTMLDetailsElement && event.target.matches(SELECT_SELECTOR)) {
        placeSelectPanel(event.target);
    }
}, true);

// Открытую панель пересчитываем и при смене размера окна (поворот телефона) — раз за кадр.
let selectResizeFrame = 0;
window.addEventListener('resize', () => {
    cancelAnimationFrame(selectResizeFrame);
    selectResizeFrame = requestAnimationFrame(() => document.querySelectorAll(`${SELECT_SELECTOR}[open]`).forEach(placeSelectPanel));
});

function placeSelectPanel(select) {
    const panel = select.open ? select.querySelector(SELECT_PANEL_SELECTOR) : null;
    if (!panel) {
        return;
    }
    const rect = select.getBoundingClientRect();
    const spaceBelow = window.innerHeight - rect.bottom;
    const spaceAbove = rect.top;
    // margin-top панели (2px) не входит в offsetHeight — без него панель впритык считалась бы влезающей.
    const needed = panel.offsetHeight + 2;
    panel.classList.toggle(SELECT_PANEL_UP_CLASS, needed > spaceBelow && spaceAbove > spaceBelow);

    // Панель открывается от левого края поля и бывает шире него, а ограничение ширины в CSS (90vw) не знает,
    // где поле: у правого края окна она уходила за край и давала горизонтальную прокрутку. Сдвигаем влево
    // ровно настолько, чтобы влезла, но не дальше левого края окна. Чистым CSS это не сделать: отступ поля
    // от края окна знает только anchor positioning, а без него старые браузеры остались бы с прокруткой.
    // Сдвиг — переменной в style: в разметке панели style нет, перерисовка острова его не сотрёт.
    panel.style.removeProperty(SELECT_PANEL_SHIFT_VAR);
    const panelRect = panel.getBoundingClientRect();
    const overflow = panelRect.right - (document.documentElement.clientWidth - SELECT_PANEL_EDGE_GAP);
    const shift = Math.min(overflow, panelRect.left - SELECT_PANEL_EDGE_GAP);
    if (shift > 0) {
        panel.style.setProperty(SELECT_PANEL_SHIFT_VAR, `${shift}px`);
    }
}

const STATIC_SELECT_SELECTOR = 'details.join-typed-selector[data-join-typed-selector-static]';

// Повторяет TypedSelectSearch.Normalize на C#: менять вместе.
function normalizeSearch(text) {
    let result = '';
    let pendingSpace = false;
    for (const ch of text.toLowerCase().normalize('NFD')) {
        const code = ch.charCodeAt(0);
        if (code >= 0x300 && code <= 0x36F) {
            continue; // Диакритика: бреве у «й», диерезис у «ё».
        }
        if (ch.trim() === '') {
            pendingSpace = result.length > 0;
            continue;
        }
        if (pendingSpace) {
            result += ' ';
            pendingSpace = false;
        }
        result += ch;
    }
    return result.normalize('NFC');
}

// Подпись JoinFormRow ссылается на <summary> списка (label for), но <summary> не labelable — браузер по клику
// на подпись ничего не сделает. Открываем список сами и ставим фокус в поиск, а без поиска — на кнопку.
// Слушатель закрытия меню выше зарегистрирован раньше: он закроет другие открытые списки, а этот откроем здесь.
document.addEventListener('click', event => {
    const label = event.target instanceof Element ? event.target.closest('label[for]') : null;
    const summary = label ? document.getElementById(label.htmlFor) : null;
    const select = summary?.matches(`${SELECT_SELECTOR} > summary`) ? summary.parentElement : null;
    if (!select) {
        return;
    }
    // В отключённом <fieldset> (панель без права, форма до загрузки WebAssembly) список не открываем —
    // как и клик по самой кнопке списка выше.
    if (select.closest('fieldset:disabled')) {
        event.preventDefault();
        return;
    }
    event.preventDefault();
    // Неактивный список не раскрываем и по подписи — как и по клику на саму кнопку (слушатель выше).
    if (summary.closest('fieldset:disabled') || summary.getAttribute('aria-disabled') === 'true') {
        return;
    }
    select.open = true;
    (select.querySelector('.join-typed-selector__search') ?? summary).focus();
});

function filterStaticSelect(select) {
    const search = select.querySelector('.join-typed-selector__search');
    const words = normalizeSearch(search?.value ?? '').split(' ').filter(word => word !== '');
    select.querySelectorAll('.join-typed-selector__list > li').forEach(item => {
        const itemSearch = item.dataset.search ?? '';
        item.hidden = !words.every(word => itemSearch.includes(word));
    });
}

function refreshStaticSummary(select) {
    const texts = [...select.querySelectorAll('.join-typed-selector__list input:checked')]
        .map(checked => checked.closest('label')?.querySelector('.join-typed-selector__text')?.textContent ?? '');
    const text = texts.length === 0 ? select.dataset.emptyText ?? '' : texts.join(', ');
    const summary = select.querySelector(':scope > summary');
    const value = summary?.querySelector('.join-typed-selector__value');
    if (value) {
        value.textContent = text;
        if (!summary.hasAttribute('aria-labelledby')) {
            summary.title = text; // У подписанного списка значение уже в имени, title читался бы дважды.
        }
    }
}

// Браузер при F5 и «назад» восстанавливает отмеченный пункт и текст поиска без события change/input —
// кнопка и фильтр должны соответствовать тому, что уйдёт в форму.
function refreshStaticSelects() {
    document.querySelectorAll(STATIC_SELECT_SELECTOR).forEach(select => {
        filterStaticSelect(select);
        refreshStaticSummary(select);
    });
}

refreshStaticSelects();
window.addEventListener('pageshow', refreshStaticSelects);

document.addEventListener('input', event => {
    const search = event.target instanceof HTMLInputElement && event.target.classList.contains('join-typed-selector__search') ? event.target : null;
    const select = search?.closest(STATIC_SELECT_SELECTOR);
    if (select) {
        filterStaticSelect(select);
    }
});

// Стрелки в группе radio сами отмечают соседний пункт и шлют change — это переход по списку, а не выбор,
// закрывать по нему панель нельзя. Флаг ставим на keydown, change приходит следом.
let arrowNavigation = false;

document.addEventListener('keydown', event => {
    const input = event.target instanceof HTMLInputElement ? event.target : null;
    if (!input?.closest(SELECT_SELECTOR)) {
        return;
    }
    if (input.classList.contains('join-typed-selector__search')) {
        if (event.key !== 'Enter') {
            return;
        }
        // Enter в поле поиска иначе отправит всю форму. Как у bootstrap-select — выбираем первый найденный пункт.
        event.preventDefault();
        const first = [...input.closest(SELECT_SELECTOR).querySelectorAll('.join-typed-selector__list > li:not([hidden]) input:not(:disabled)')][0];
        first?.click();
        return;
    }
    arrowNavigation = event.key.startsWith('Arrow');
});

document.addEventListener('change', event => {
    const input = event.target instanceof HTMLInputElement ? event.target : null;
    const select = input?.closest(SELECT_SELECTOR);
    if (!select || input.classList.contains('join-typed-selector__search')) {
        return;
    }
    if (select.matches(STATIC_SELECT_SELECTOR)) {
        refreshStaticSummary(select);
    }
    const byArrow = arrowNavigation;
    arrowNavigation = false;
    // Одиночный выбор сделан — закрываем, как закрывался обычный <select>. Несколько пунктов отмечают с открытой панелью.
    if (input.type === 'radio' && !byArrow) {
        select.open = false;
        select.querySelector(':scope > summary')?.focus();
    }
});

// Окна JoinDialog.razor без интерактивности (статическая страница, остров до загрузки WebAssembly).
// Открывает окно элемент с data-join-dialog-open="<id окна>", закрывает — элемент с data-join-dialog-close
// внутри окна (крестик, кнопка отмены). В интерактивном острове те же атрибуты тоже срабатывают: окно
// закрывается дважды — здесь и через Blazor, повторный close() у закрытого окна ничего не делает,
// а событие close, по которому Blazor узнаёт о закрытии, браузер шлёт одно.
document.addEventListener('click', event => {
    const target = event.target instanceof Element ? event.target : null;

    const opener = target?.closest('[data-join-dialog-open]');
    if (opener) {
        const dialog = document.getElementById(opener.dataset.joinDialogOpen);
        if (dialog instanceof HTMLDialogElement) {
            event.preventDefault(); // Кнопка открытия внутри формы не должна её отправлять.
            if (!dialog.open) {
                dialog.showModal();
            }
        }
        return;
    }

    const dialog = target?.closest('[data-join-dialog-close]')?.closest('dialog');
    if (dialog?.open) {
        dialog.close();
    }
});

// Крестик JoinSiteBanner.razor. Без скрипта форма отправляется как обычно, и сервер возвращает на ту же
// страницу; здесь запрос уходит в фоне, а баннер исчезает сразу. redirect: 'manual' — переход, которым
// сервер отвечает на обычную отправку, не нужен, cookie из такого ответа браузер всё равно сохраняет.
document.addEventListener('submit', async event => {
    const form = event.target instanceof Element ? event.target.closest('form[data-join-site-banner-dismiss]') : null;
    const banner = form?.closest('.join-site-banner');
    if (!banner) {
        return;
    }

    event.preventDefault();
    banner.hidden = true;
    try {
        // keepalive: запрос дойдёт, даже если сразу после крестика перейти по ссылке
        const response = await fetch(form.action, { method: 'POST', redirect: 'manual', keepalive: true });
        if (!response.ok && response.type !== 'opaqueredirect') {
            throw new Error(`HTTP ${response.status}`);
        }
    } catch (error) {
        console.error('Не удалось закрыть баннер', error);
        banner.hidden = false; // Закрытие не сохранилось — не делаем вид, что баннера больше не будет
        form.querySelector('button')?.focus(); // Скрытая кнопка потеряла фокус
    }
});

// JoinButton.razor. Нажатие на кнопку уводит фокус из поля, поле проверяется, и сообщение об ошибке над кнопкой
// исчезает или появляется — кнопка уезжает из-под курсора между нажатием и отпусканием. Клик тогда достаётся
// общему предку, и форма молча не отправляется. Отдаём такой клик нажатой кнопке. Если сдвинули сам указатель,
// это отмена нажатия, как у любой кнопки, — не вмешиваемся.
const PRESS_MOVE_TOLERANCE = 4;
let press = null;

document.addEventListener('pointerdown', event => {
    const button = event.button === 0 && event.target instanceof Element ? event.target.closest('.join-button') : null;
    press = button && { button, x: event.clientX, y: event.clientY, rect: button.getBoundingClientRect() };
}, true);
document.addEventListener('click', event => {
    const { button, x, y, rect } = press ?? {};
    press = null;
    // detail = 0 — клик с клавиатуры или из скрипта, с модификаторами — открытие ссылки в новой вкладке.
    if (!button?.isConnected || event.detail === 0 || event.ctrlKey || event.shiftKey || event.metaKey || event.altKey
        || !(event.target instanceof Element) || button.contains(event.target) || !event.target.contains(button)
        || Math.hypot(event.clientX - x, event.clientY - y) > PRESS_MOVE_TOLERANCE) {
        return;
    }
    const { left, top } = button.getBoundingClientRect();
    if (left === rect.left && top === rect.top) {
        return; // Кнопка на месте — с её края увели указатель.
    }
    // Исходный клик дальше не пускаем: он закрыл бы меню, которое сейчас откроется, и дошёл бы до обработчиков предка.
    event.preventDefault();
    event.stopImmediatePropagation();
    button.click();
}, true);

// JoinCollapsibleText.razor: помещается ли текст в свёрнутые строки. Пользовательский элемент, а не слушатель на
// document: браузер сам сообщает о появлении каждого такого текста, в том числе в острове, отрисованном позже.
// ResizeObserver следит за шириной страницы, загрузкой картинок и сменой содержимого.
class JoinCollapsibleText extends HTMLElement {
    static observedAttributes = ['data-join-text'];

    #observer = new ResizeObserver(() => this.#measure());

    constructor() {
        super();
        // Свернули текст, который за это время стал помещаться: размер не изменится, и наблюдатель промолчит.
        // toggle и scroll не всплывают, поэтому слушаем на погружении.
        this.addEventListener('toggle', () => this.#measure(), true);
        // Фокус или якорь в скрытой части: браузер прокрутил бы текст внутри обрезанного блока без полосы
        // прокрутки, и первые строки пропали бы. Раскрываем.
        this.addEventListener('scroll', event => {
            if (event.target === this.#body && this.#body.scrollTop > 0) {
                this.querySelector(':scope > details').open = true;
            }
        }, true);
    }

    get #body() {
        return this.querySelector(':scope > .join-collapsible-text__body');
    }

    // Enhanced navigation Blazor убирает атрибуты, которых нет в новом HTML, — ставим отметку заново.
    attributeChangedCallback(name, oldValue, newValue) {
        if (newValue === null) {
            this.#measure();
        }
    }

    connectedCallback() {
        // Blazor вставляет элемент раньше, чем его содержимое; микрозадача выполнится, когда всё уже на месте.
        queueMicrotask(() => {
            const body = this.#body;
            if (this.isConnected && body) {
                this.#observer.observe(body);
                this.#observer.observe(body.firstElementChild);
            }
        });
    }

    disconnectedCallback() {
        this.#observer.disconnect();
    }

    #measure() {
        const body = this.#body;
        // Раскрытый текст не мерим: высота не ограничена, и переключатель пропал бы вместе с «Свернуть».
        // Скрытый (закрытая вкладка, панель) — тоже: у него нет размеров, наблюдатель сработает при показе.
        if (body && body.clientWidth > 0 && !this.querySelector(':scope > details[open]')) {
            // Пиксель — на округление: scrollHeight и clientHeight целые, высота строки — нет.
            this.setAttribute('data-join-text', body.scrollHeight <= body.clientHeight + 1 ? 'fits' : 'clipped');
        }
    }
}

// Модуль может выполниться дважды: тегом в layout и инициализатором Blazor по другому адресу.
if (!customElements.get('join-collapsible-text')) {
    customElements.define('join-collapsible-text', JoinCollapsibleText);
}

// Вкладки JoinTabs.razor. Стрелки и якорь в адресе — в обоих режимах; само переключение здесь только на
// статической странице (data-join-tabs-static), в интерактивном острове переключает Blazor.
// Содержимое неоткрытой вкладки лежит в <template>: браузер его не грузит и не выполняет. При первом
// открытии переносим его в панель, дальше панель только скрываем — введённое в ней не теряется.

const TAB_SELECTOR = '.join-tabs__tab';

function tabsOf(tab) {
    return [...tab.closest('.join-tabs__list').querySelectorAll(TAB_SELECTOR)];
}

function selectStaticTab(selected) {
    for (const tab of tabsOf(selected)) {
        const active = tab === selected;
        tab.setAttribute('aria-selected', String(active));
        tab.tabIndex = active ? 0 : -1;
        const panel = document.getElementById(tab.getAttribute('aria-controls'));
        if (panel === null) {
            continue;
        }
        const template = active ? panel.querySelector(':scope > template[data-join-tab-content]') : null;
        if (template) {
            panel.replaceChildren(template.content);
        }
        panel.hidden = !active;
    }
}

document.addEventListener('click', event => {
    const tab = event.target instanceof Element ? event.target.closest(TAB_SELECTOR) : null;
    if (!tab) {
        return;
    }
    // Вкладку выбрали — якорь, с которым открыли страницу, больше не ждём.
    pendingTabObserver?.disconnect();
    pendingTabObserver = null;
    if (tab.closest('.join-tabs').hasAttribute('data-join-tabs-static')) {
        selectStaticTab(tab);
    }
    // replaceState, а не location.hash: переключение не прокручивает страницу и не копит записи в истории.
    // Адрес полный: относительный '#…' разрешился бы от <base href>. Состояние истории принадлежит Blazor — сохраняем.
    const url = new URL(location.href);
    url.hash = tab.getAttribute('aria-controls');
    history.replaceState(history.state, '', url);
});

// Стрелки только переносят фокус, открывают Enter и пробел: иначе проход по вкладкам загрузил бы их все.
document.addEventListener('keydown', event => {
    const tab = event.target instanceof Element ? event.target.closest(TAB_SELECTOR) : null;
    if (!tab || event.ctrlKey || event.altKey || event.metaKey || event.shiftKey) {
        return;
    }
    const tabs = tabsOf(tab).filter(x => !x.matches(':disabled'));
    const index = tabs.indexOf(tab);
    const next = {
        ArrowLeft: tabs.at(index - 1),
        ArrowRight: tabs[(index + 1) % tabs.length],
        Home: tabs[0],
        End: tabs.at(-1),
    }[event.key];
    if (next) {
        event.preventDefault();
        next.focus();
    }
});

// Остров до загрузки WebAssembly неактивен или ещё не появился: вкладку по якорю он откроет сам, когда оживёт,
// а здесь дожидаемся этого, чтобы прокрутить к ней.
let pendingTabObserver = null;

function openTabFromHash() {
    pendingTabObserver?.disconnect();
    pendingTabObserver = null;
    if (tryOpenTabFromHash(false)) {
        return;
    }
    pendingTabObserver = new MutationObserver(() => {
        if (tryOpenTabFromHash(true)) {
            pendingTabObserver?.disconnect();
            pendingTabObserver = null;
        }
    });
    pendingTabObserver.observe(document.documentElement, { childList: true, subtree: true });
}

// Возвращает true, когда ждать больше нечего: вкладка открыта или якорь ведёт не на вкладку.
function tryOpenTabFromHash(waited) {
    const id = decodeHash(location.hash.slice(1));
    if (id === '') {
        return true;
    }
    const tab = [...document.querySelectorAll(TAB_SELECTOR)].find(x => x.getAttribute('aria-controls') === id);
    if (!tab) {
        return document.getElementById(id) !== null;
    }
    if (tab.matches(':disabled')) {
        return false;
    }
    const wasSelected = tab.getAttribute('aria-selected') === 'true';
    if (!wasSelected) {
        tab.click();
    }
    // Пока панель была скрыта, браузеру некуда было прокручивать. Уже открытую вкладку не трогаем.
    if (!wasSelected || waited) {
        tab.closest('.join-tabs').scrollIntoView({ block: 'nearest' });
    }
    return true;
}

openTabFromHash();
window.addEventListener('hashchange', openTabFromHash);
// Ссылку на якорь той же страницы Blazor перехватывает и меняет адрес через pushState, а hashchange при этом
// не приходит. Ждём, пока отработают остальные обработчики клика, и проверяем, что переход состоялся.
document.addEventListener('click', event => {
    const link = event.target instanceof Element ? event.target.closest('a[href*="#"]') : null;
    if (link) {
        setTimeout(() => {
            if (link.href === location.href) {
                openTabFromHash();
            }
        });
    }
});

// Переход по статическим страницам без перезагрузки (enhanced navigation): модуль второй раз не выполняется.
export function afterWebStarted(blazor) {
    blazor.addEventListener('enhancedload', openTabFromHash);
}
