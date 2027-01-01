# VORNE

Мультиплеерная игра от первого лица о жизни в затопленном архипелаге. Проект в разработке. Публичный выпуск не одобрен.

Новому участнику нужны [доска задач](docs/BOARD.md), [контракты](docs/CONTRACTS.md), [дизайн](docs/brief/GAME_DESIGN.md) и [критерии проверки](docs/brief/QUALITY_GATES.md). Актуальная ветка указана на доске.

## Рабочее окружение

До первого открытия папки `VORNE` в редакторе выполните подготовку графики. Она восстанавливает локальные данные по сохранённым GUID. Используйте Windows x64, .NET Framework 4.8, PowerShell 7.2+, Blender 5.3.1 и Unity 6000.7.1f1 LTS с Windows Dedicated Server Build Support. Для тестов домена нужен .NET SDK 11. HDRP 17.7.0, Input System и Unity Transport разрешает UPM. Путь до Unity.exe задаёт `UNITY_EDITOR`, до blender.exe — `BLENDER_EXE`. При стандартной установке доступны поиск через Unity CLI и папку Program Files. Запускайте команды в корне с закрытым проектом. [Подробности и повторная подготовка из кэша](docs/ART.md).

```powershell
./Tools/PrepareArt.ps1 -Verify
./Tools/Unity.ps1 -Task Validate
./Tools/Unity.ps1 -Task Server
./Tools/Unity.ps1 -Task Client
```

Сборки и локальные журналы пишутся в `Build`, в коммиты не входят. Первичная компиляция шейдеров занимает время. Не публикуйте необработанные логи Unity, ключи сервера, профили клиентов и сохранения. Сцену `Assets/Vorne/Scenes/Coast.unity` использует клиент, `Server.unity` — выделенный сервер.

Материалы проекта учитываются в [реестре](docs/ASSETS.md). Лицензия на исходники всей игры владельцем пока не назначена.
