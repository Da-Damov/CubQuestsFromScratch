# PORTING_MAP — якоря HTML → артефакты Avalonia → скиллы

Читать HTML только указанными якорями (поиск по строке-якорю, ±100 строк).

| Якорь в reference/questforge-desktop.html | Артефакт | Скилл |
|---|---|---|
| `const REGISTRY_XML=` | Core/Registry.cs + data/registry.xml (rename attr→attribute, +close) | 02 |
| `function validate()` | Core/QuestValidator.cs (+ дельты SPEC §8) | 02 |
| `function questXML(` / `nodeXML(` / `attrStr(` | Core/QuestXmlWriter.cs | 02 |
| `function zipStore(` / `crc32(` | Core/ZipExport.cs (System.IO.Compression) | 02 |
| `function seed(` / `load(` / `save(` / `snap(` | Core/ProjectStore.cs | 02 |
| CSS `.blk{` + clip-path полигоны + `--nd/--th/--a/--b` | Core/BlockGeometry.cs (точки) | 02 |
| `const TINT=` | Core/TagTint.cs | 03 |
| `:root{` и `[data-theme="light"]{` | UI/Themes.cs (ResourceDictionary ×2) | 03 |
| `paintText(` | UI/ColoredText.cs (Inlines) | 03 |
| `setPick/refreshPicker/cpMove` | UI/HsvPicker.cs | 03 |
| `blkHTML(` / `label(` / `sum(` | UI/Controls/Block*.cs (simple/container/soft) | 03 |
| `.tawrap/.taback/.tafront` | UI/ColoredTextEditor.cs (авто-рост) | 03 |
| `renderCanvas(` / `.canvas-tail` | UI/CanvasView.cs | 04 |
| click/ctrl-клик/marquee (`#marquee`) | UI/Selection.cs | 04 |
| `updateDrop/showLineAt/asTick` | UI/DragEngine.cs (pointer) | 04 |
| mobile: `startTouchDrag/updateTouchDrop/.touch-ghost` | UI/DragEngine.Touch.cs | 04 |
| `renderPalette/resolveTarget/SHAPES` | UI/PalettePanel.cs | 05 |
| `renderTree(` | UI/TreePanel.cs | 05 |
| `inspectorHTML/fieldHTML/cpickerHTML` | UI/InspectorPanel.cs | 05 |
| `problemsHTML/xmlTabHTML/hlXML` | UI/ProblemsPanel.cs, UI/XmlPanel.cs | 05 |
| `renderHome(` | UI/HomeView.cs | 05 |
| `openModal/toast/openRegistry/GUIDE` | UI/Dialogs.cs, UI/Toasts.cs | 05 |
| разметка `#home/#app/#main` | UI/Shells/DesktopShell.axaml | 06 |
| mobile `#mnav/#sheet/#selbar/.tabpane` | UI/Shells/MobileShell.axaml | 06 |
| экспорт-модалка + пути Quests | UI/ExportFlow.cs + Android SAF | 06 |
| mobile-HTML целиком НЕ читать; только тач-якорь выше | — | 04 |

## Скиллы → подшаги (коммиты)
01 bootstrap: layout-audit / fonts / skeleton
02 core: models / registry / dictionaries / geometry / xml / validator / storage-zip / tests
03 ui-blocks: themes / silhouette / blocks / colored-text / editor / picker / icons
04 ui-canvas: canvas / selection / drag / touch
05 ui-panels: palette / tree / inspector / xml+problems / home / dialogs
06 shells: desktop / mobile / android-head / export-SAF
07 release: parity-fixtures / checklist / build / sign / push

## Фикстуры
reference/fixtures/{MyQuest,WarriorFirstQuest,DailyViking}.xml — эталон экспорта демо-проекта.
Получены из правил questXML/nodeXML. При расхождении фикстуры с кодом HTML-функций —
HTML первичен, фикстуру править отдельным коммитом с пометкой.
