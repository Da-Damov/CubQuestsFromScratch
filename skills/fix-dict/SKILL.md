# Skill fix-dict — контракт словарей (разблокировка 05/inspector)
Читать: AGENTS.md, docs/SPEC.md §4,§7,§9, Core-загрузчик словарей + его тесты.
НЕ читать: reference/*.html, полные словари (только схема + 20 строк).
Шаги (каждый = коммит):
1. spec: заменить SPEC §4 на 4a/4b, дополнить §7, закрыть пункт §9.
2. core: ввести TableSpec (kind, key[], required[], numeric[]) и явные спеки
   для 9 файлов по таблице §4. Загрузчик принимает спеку, автоопределение запрещено.
   named: пропуск по name/ru-правилам; indexed: пропуск по data/hex.
   Числовые колонки — int из number|string. ru fallback = name.
3. tests: spawner_colors → 64 строки, ключи 0..63, hex валиден;
   mobs-фрагмент → id int; sprites → 5 строк, ключ atlas+name;
   строка с пустым name в named → пропущена; строка с data=64 → пропущена.
4. path: если файл лежит в data/spawner_colors.json — git mv в
   data/dictionaries/spawner_colors.json; путь зафиксировать в SPEC §4.
DoD: dotnet build без warning, все тесты зелёные, 4 коммита, push-slop.sh.
Запрещено: добавлять name/ru в spawner_colors.json; менять данные ради загрузчика.