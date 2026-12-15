# Skill 05 — панели, home, диалоги
Читать: SPEC §4,§5,§10; PORTING_MAP строки 05; якоря: renderPalette/renderTree/
inspectorHTML/problemsHTML/xmlTabHTML/renderHome/openModal/toast/openRegistry.
Шаги:
1. PalettePanel: карточки с формами-семействами, легенда, поиск, категории, контекст-хинт,
   sys-шаги (#end/#end_dark_side) вставляются кликом в корень.
2. TreePanel: fold, dnd папок/квестов, rename/move/delete-модалки, действия absolute (без скачков).
3. InspectorPanel: ... Предусловие: скилл fix-dict выполнен (indexed-таблицы грузятся).
   Data-пикер берёт цвета из spawner_colors (ключ data), мобов из mobs (ключ name).
4. XmlPanel (подсветка hlXML→Inlines, copy, download) + ProblemsPanel (goto).
5. HomeView: карточки проектов, превью-дерево, rename/dup/delete(+undo), поиск/сортировки.
6. Dialogs/Toasts/RegistryViewer (вкладки «Теги»/«Как добавлять», скачивание registry.xml).
DoD: все строки RU совпадают с HTML дословно; 6 коммитов.
Запрещено: новые пользовательские строки «от себя».
