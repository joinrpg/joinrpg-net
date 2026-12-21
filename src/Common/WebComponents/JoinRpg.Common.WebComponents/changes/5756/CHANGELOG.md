### Добавлено
- `LoadFailureExtensions.TryLoadAsync` — первичная загрузка данных острова с понятной ошибкой вместо вечного «Идёт загрузка…»: отказ сервера (`ServerProblemException`) превращается в «Не удалось загрузить: причина», остальные сбои пишутся в лог и показываются общим текстом `UnknownFailureMessage`. ([#5756](https://github.com/joinrpg/joinrpg-net/issues/5756))
