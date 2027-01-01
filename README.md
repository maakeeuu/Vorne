# VORNE

Мультиплеерная игра от первого лица о жизни в затопленном архипелаге. Проект в разработке. Публичный выпуск не одобрен.

Новому участнику нужны [доска задач](docs/BOARD.md), [контракты](docs/CONTRACTS.md), [дизайн](docs/brief/GAME_DESIGN.md) и [критерии проверки](docs/brief/QUALITY_GATES.md). Актуальная ветка указана на доске.

## Рабочее окружение

Открывайте папку `VORNE` через Unity 6000.7.1f1 LTS с Windows Dedicated Server Build Support. HDRP 17.7.0, Input System и Unity Transport разрешает UPM. Используйте Windows x64, .NET Framework 4.8 и PowerShell. Версию Editor можно задать переменной окружения `UNITY_EDITOR`, иначе скрипт ищет её через Unity CLI. Запускать с закрытым проектом.

```powershell
./Tools/Unity.ps1 -Task Validate
./Tools/Unity.ps1 -Task Server
./Tools/Unity.ps1 -Task Client
```

Сборки и локальные журналы пишутся в `Build`, в коммиты не входят. Первичная компиляция шейдеров занимает время. Не публикуйте необработанные логи Unity, ключи сервера, профили клиентов и сохранения. Сцену `Assets/Vorne/Scenes/Coast.unity` использует клиент, `Server.unity` — выделенный сервер.

Материалы проекта учитываются в [реестре](docs/ASSETS.md). Лицензия на исходники всей игры владельцем пока не назначена.
