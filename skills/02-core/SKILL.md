# Skill 02 — QuestForge.Core (без Avalonia)
Читать: SPEC §2,§4,§5,§6,§7,§8; PORTING_MAP строки Core; якоря HTML по таблице.
Проект net(TFM из PROJECT_LAYOUT). System.Text.Json + System.IO.Compression + XDocument.
Шаги (каждый = коммит + тесты где указано):
1. Models: Project/Folder/Quest/Block по SPEC §6.
2. Registry: парсер data/registry.xml (элемент <attribute>); из HTML-константы создать
   data/registry.xml: rename attr→attribute, добавить тег close, убрать end у option.
   Тест: количество тегов = как в HTML-константы +1 (close).
3. Dictionaries: загрузчик по SPEC §4 (trim/синонимы/мусор/дедуп/notes/id-int).
   Тест: фрагменты items.json/mobs.json из репо парсятся, хвостовые пробелы сняты.
4. Geometry: точки силуэтов по SPEC §2. Тест: вектор W=100,H=40 совпадает.
5. XmlWriter: questXML/nodeXML/attrStr 1:1 (пустая строка после <quest>, между step).
   Тест: демо-проект seed (из HTML `function seed(`) → байт-в-байт с reference/fixtures/*.xml.
6. Validator: validate() 1:1 + дельты SPEC §8. Тест: список проблем демо-проекта пуст;
   синтетические битые квесты (из HTML-правил) дают те же RU-тексты.
7. Storage+Zip: ProjectStore (autosave 250, undo 60), ZipExport (store, UTF-8 flag, tree 1:1).
DoD: все тесты зелёные; хардкода имён/тегов/цветов нет; 7 коммитов в slop.
Запрещено: ссылки на Avalonia; читать HTML целиком.
