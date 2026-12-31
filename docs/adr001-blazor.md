Проблема:
==
Joinrpg в настоящий момент имеет UI составленный классическим подходом (ASP.NET MVC, Razor). Это UI очень удобен для быстрого прототипирования, но не поддерживает AJAX.
Для добавления AJAX на страницу приходится писать по месту плохо структурированный код на JS на устаревших древних технологиях (bootstrap, jquery).  
При этом AJAX критичен для работы Joinrpg в некоторых местах
Мы бы хотели попробовать Blazor. При этом мы не имеем возможности переписать весь с проект с нуля

Решение:
==
Создание «островов» функциональности в виде больших виджетов Blazor components, которые добавляют интерактивности в нужных местах.
Blazor исполняется на клиенте (в режиме WebAssemblyPrerendered)
Каждый такой виджет состоит из отдельных маленьких Razor Components (типа ссылка, лейбл, кнопка) которые не несут логики и могут исполнятся как на клиенте (в составе Blazor) так и на сервере (в составе обычных Razor шаблонов)

Подробности
==

Пример компонента
---

https://github.com/joinrpg/joinrpg-net/blob/2794a2be029740970ec199ae30af7b313fe849aa/src/JoinRpg.Web.GameSubscribe/MasterSubscribeList.razor 
Компонент умеет как принимать готовую модель, так и вызывать клиента для ее загрузки. Это необходимо для пререндеринга.
Сейчас компонент умеет рендерится в трех режимах:
Рендерится на сервере в HTML и подставляется в страницу
Принимает готовую модель в параметры и рендерится на клиенте
Принимает id в параметры, вызывает сервер для загрузки данных и рендерится на клиенте
Компонент интерактивный, сам обрабатывает клики

Пример как положить компонент на страницу https://github.com/joinrpg/joinrpg-net/blob/2794a2be029740970ec199ae30af7b313fe849aa/src/JoinRpg.Portal/Views/GameSubscribe/ByMaster.cshtml 

JoinRpg.Blazor.Client
---
Собирает все нужные куски и рендерит на клиенте

Интерфейсы доступа к данным 
---
Пример IGameSubscribeClient. Интерфейс, который может быть реализован два раза:
https://github.com/joinrpg/joinrpg-net/blob/2794a2be029740970ec199ae30af7b313fe849aa/src/JoinRpg.Blazor.Client/ApiClients/GameSubscribeClient.cs - на клиенте, дергает API
https://github.com/joinrpg/joinrpg-net/blob/2794a2be029740970ec199ae30af7b313fe849aa/src/JoinRpg.WebPortal.Managers/Subscribe/SubscribeViewService.cs - на сервере, непосредственный доступ к данным. Используется из контроллеров (API и MVC)

Авторизация
---
Клиент использует те же куки, что и обычное веб-приложение
Чтобы предовратить CSRF, ему в специальной куке присылается стандартный ASP.NET antiforgery token (https://github.com/joinrpg/joinrpg-net/blob/2794a2be029740970ec199ae30af7b313fe849aa/src/JoinRpg.Blazor.Client/ApiClients/GameSubscribeClient.cs 
https://github.com/joinrpg/joinrpg-net/blob/e86cd11cb594969613309f99901b7e845bcd8d5f/src/JoinRpg.Portal/Infrastructure/CsrfTokenCookieMiddleware.cs 

Острова в IdPortal
---
IdPortal устроен так же (#6732). Blazor Server в нём отключён: circuit живёт в памяти одного пода и не даёт развернуть вторую реплику; возврат ловит `RenderModeScenario`. Отличия от Portal:
 - Страница (`@page`, `[Authorize]`, заголовок) статическая и лежит в `JoinRpg.IdPortal`, остров — в `JoinRpg.IdPortal.Client`.
 - Остров пререндерится, но данные грузит только в браузере (`RendererInfo.IsInteractive`), до этого показывает `JoinLoadingMessage`.
 - Antiforgery-токен Blazor Web App передаёт в WASM сам (`AntiforgeryStateProvider`), отдельной cookie нет. Клиент шлёт его в заголовке `RequestVerificationToken` через `PostWithAntiforgeryAsync`.
 - API — minimal API в группе `/webapi` (`WebApiRegistration`). Вход и токен проверяет вся группа, поэтому новые эндпоинты добавлять в неё, а админские — в подгруппу с проверкой роли (`OAuthClientsEndpoints`). `UseAntiforgery()` запросы с JSON не отклоняет.

Организация по проектам
---
 - Есть проект Joinrpg.Blazor.Client — собирает весь код в одно место, также содержит реализации ApiClient
 - Есть проект JoinRpg.Common.WebComponents — содержит неинтерактивные компонентики, из которых в перспективе можно собрать «фреймворк» стандартных JoinRpg компонентов
 - Есть проект JoinRpg.Web.ProjectCommon — содержит интерактивные компоненты, которые переиспользуются в различных фичах. Отличается от предыдущего тем, что связан с конкретикой JoinRpg и умеет загружать данные. Пример: выбор групп
 - Есть проекты по фичам, например JoinRpg.Web.GameSubscribe — хранит весь интерактивный код по фичам, может исполнятся на клиенте и на сервере

Что делать при необходимости использовать готовый Partial
---
Если это Partial без интерактива, необходимо содержимое его перенести в компонент JoinRpg.Common.WebComponents и заменить Partial вызовом статического рендеринга компонента.
Если с интерактивом — скорее всего придется нормально рефакторить, но тогда он вряд ли используется больше чем в одном месте.

Дальнейшие планы
---
 - Шико посмотреть PR (особенно компоненты)
 - Сделать пример как занести Partial в компоненты
 - Реализовать на Blazor стандартный открывающийся диалог. 
 - Использовать его на форме заявки
 - Перенести комменты в Blazor
 
