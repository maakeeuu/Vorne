# VORNE — план тестирования

## 1. Среды и воспроизводимость
До тестирования: commit/build ID, Unity/пакеты, ОС/CPU/GPU/RAM/VRAM, настройки, seed/WorldSpec, протокол, клиент/host/server версии, тестовый аккаунт, время и ожидаемый результат. Использовать отдельные безопасные test saves, не разрушать живые миры. Не выдавать редакторский Play Mode за независимую пару клиентов. Минимум: EditMode, PlayMode, Windows standalone client, listen host, отдельный dedicated, два клиента (по возможности две физические машины и разные сети). Реальные лог/скриншот/видео, repro steps. Все тесты здесь запланированы, не исполнены.

## 2. Автоматические слои
- Pure/domain EditMode: item stacks, transactions, crafting, durability max reduction, loot tables with seeded PRNG, progression, building ownership/support/decay, damage, survival thresholds, config limits, serialization roundtrip/migration, idempotency, events cooldown. Boundary/negative/empty values, concurrency simulation.
- PlayMode: scene/prefab validation, character movement/swim/ladder, building snap/overlap, water transition, UI inputs, animation and collider alignment, POI route, spawn accessibility, load/unload, NPC behavior, audio states, asset reference integrity.
- Integration: dedicated process + independent clients using test harness or manual run, request validation, snapshots/reconnect, saves and crash recovery. Test genuine internet reachability separately. Test runner should produce exit codes and XML/log; batch scripts choose actual installed editor, -runTests and supported flags verified in official docs of pinned version.
- Generation: 100+ seeds per WORLD_GENERATION, hash reproducibility, invalid settings fast failure. Run on both machines if possible. Test POI templates individually and sample seeds visually.
- No artificial success: failed/skip/not run are distinct, flaky tests repro and fix. Tests must assert state not just absence of exceptions.

## 3. Manual/integration matrix
| ID | Действия | Ожидается |
|---|---|---|
| T01 | Новый мир, разные валидные/невалидные настройки, preview | правильный manifest, пригодный случайный берег, объяснение невозможных настроек |
| T02 | Два клиента и host/dedicated; join wrong version/password, disconnect/reconnect | корректный контроль доступа, отсутствие клонирования игрока |
| T03 | Добыть дерево/камень/руду, крафт, split/merge, переносы из двух клиентов | верные стаки, серверная проверка, без дюпов |
| T04 | Переход выживания, голод/жажда/температура/отравление/кровотечение, лечение | состояния понятны, правильные ограничения |
| T05 | Наземный и плавучий фундамент, snap, дверь/замок/шкаф, 5 материалов | правильные коллизии/права, неподвижная платформа |
| T06 | Upkeep иссяк, владелец offline, другой игрок наносит урон, рестарт сервера | decay консистентен, рейд разрешён во время работы, без физического затопления |
| T07 | Стрельба по броне/зонам, перезарядка, отдача, обвесы, ремонт | динамика и честный урон, расход ammo/прочности, max снижается при ремонте |
| T08 | Смерть на суше и воде, лут несколькими игроками, respawn | полная потеря вещей, ровно одна передача, доступный лут, нет protected container |
| T09 | Плот/лодка, вход/выход, управление в latency, cargo, смерть/exit/reconnect | корректная authority, отсутствие clipping/телепорта/дюпа |
| T10 | Погружение, кислород/баллон, заплыв в POI, гарпун/нож, попытка обычного выстрела | кислород/видимость и возврат, эксклюзивный лут, запрет обычного оружия |
| T11 | Охрана РТ, звук/погоня/смерть, NPC loot, низкий онлайн | NPC реагирует, не застревает и не преследует по океану без основания |
| T12 | Случайное и игроком инициируемое событие, одновременный запуск, cleanup | серверные таймеры/индикаторы, один reward, завершение |
| T13 | Контекстный лут, респавн при разном онлайне, игрок рядом | правильные категории, ограниченные коэффициенты, нет spawn перед глазами |
| T14 | Купля/продажа, нехватка денег/слотов, одновременные сделки, PvP в safe zone | атомарность, честная цена и политика зоны |
| T15 | Изучить предмет/дерево/редкий чертёж, повтор, restart | только разрешённый рецепт, сохранённый прогресс |
| T16 | Команда/invite, лимит, маркеры, чат, совместная авторизация, выход | права обновляются, нет чужих данных, валидация чата |
| T17 | Солнце/ночь/дождь/туман/гроза/шторм, rejoin | консистентные состояния, эффекты и масштабирование |
| T18 | Сохранение, штатный shutdown, kill во время save, повреждённый тестовый файл, restore, manual wipe | атомарность/backup/migration, предупреждение, wipe только подтверждённый |
| T19 | LAN, direct, public/private discovery, WAN на разных сетях, недоступный NAT | реальные достижимые серверы, ошибки объяснены, не ложная доступность |
| T20 | Неправильные команды: чужая вещь/дверь/покупка/урон/повтор/слишком частый запрос | отклонение без мутации, разумный rate limit |
| T21 | Весь UI: menu, inventory, crafting, host, settings, map preview, HUD, resolution focus | читаемость, отсутствие placeholder, реальные состояния сервера |
| T22 | Сквозная сессия 30–60 мин, основное PvP с двумя/несколькими людьми | полноценный цикл, нет скучного тупика/критических багов |
| T23 | Perf: лодка на скорости, город/подводный POI, большая база, storm, много клиентов | измеренные бюджеты OPTIMIZATION, честный max online |
| T24 | Чистая установка клиента и server archive, save path, инструкция независимым тестером | старт без editor/ручного исправления, лог ошибок, readable instructions |

## 4. Нагрузочный/сетевой тест
Последовательно 2, 4, 8 игроков или максимально доступный реальный/ботовый эквивалент. Не считать симулированный клиент настоящим человеком и не экстраполировать неподтверждённое число. При тесте нагрузки отдельный host, несколько clients, обычный бой/стройка/погружение, массовый ресурс/лут, несколько одновременных команд и перемещения между чанками. Имитация задержки (например, 50/100/200 ms RTT), jitter и потери 1–5% через тестовый транспорт/инструмент; не менять живую сеть пользователя. Проверять reconciliation, reconnect и повтор команды. База вне interest всё равно decay/сохранена. Server soak 4+ часа с рестартом и наблюдением memory/tick/journal. Не заявлять способность выдержать 16/32/64 без подтверждения.

## 5. Игровое тестирование и баланс
Попросить приглашённых тестеров сыграть без подсказок разработчика. Записать время до первого инструмента, базы, лодки, ныряния, первой перестрелки и возврата; причины смерти, непонятные кнопки, маршруты и повторные вылазки. Оценивать напряжение/отзывчивость, читаемость атак и лута, ценность эксклюзивных ресурсов, утомительность фарма, причины не возвращаться. Изменения числового баланса предложить по данным, механики не менять. Согласовать стартовую вместимость/глубины/погоду/экономику на основании тестов.

## 6. Релизный отчёт
Шаблон: Build/commit, платформы, hardware+FPS/1% low/память, max tested concurrent, seed/config, T01–T24 pass/fail/not run и ссылки на evidence, P0–P3, save migration/restore result, лицензии, известные WAN/NAT ограничения, размер архива и hash, owner decision. Все G01–G12 QUALITY_GATES должны быть закрыты либо не объявлять публичный релиз. Доказательства хранить в разрешённом месте; не публиковать персональные данные, токены и неавторизованные ассеты.
