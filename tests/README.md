# Тесты

Проект `CubQuestsFromScratch.Tests` (xUnit 2.9.2, `Microsoft.NET.Test.Sdk` 17.11.2,
`xunit.runner.visualstudio` 2.8.2 — версии по локальному кэшу NuGet). Ссылается на
`src/CubQuestsFromScratch` и проверяет `Core` (SPEC §2, §4–§8):

- `ModelsTests` — JSON проекта (SPEC §6): форма папки/квеста, roundtrip, терпимость;
- `RegistryTests` — `data/registry.xml`: тегов ровно столько же, сколько в HTML
  `REGISTRY_XML`, плюс `close`; `<attribute>`, `option` без `end`, паритет `allowed`;
- `DictionaryTests` — табличные словари (SPEC §4): Trim, синонимы колонок, мусор,
  дедуп, `notes`, `id` int;
- `BlockGeometryTests` — тест-вектор силуэта (SPEC §2) и модификаторы;
- `SeedXmlTests` / `QuestXmlWriterTests` — `questXML/nodeXML/attrStr` 1:1, демо-проект
  `seed()` байт-в-байт с `reference/fixtures/*.xml`;
- `ValidatorTests` — `validate()` HTML + дельты SPEC §8, демо-проект, синтетика;
- `StorageZipTests` — `ProjectStore` (автосейв 250 мс, undo 60) и `ZipExport`
  (store, UTF-8 flag, дерево папок 1:1).

Фикстуры: `reference/fixtures/*.xml` — читать оттуда, копии в тестах не плодить.
`RepoPaths` находит корень репозитория по `data/registry.xml` + `reference/`.

```bash
dotnet test tests/CubQuestsFromScratch.Tests/CubQuestsFromScratch.Tests.csproj
```
