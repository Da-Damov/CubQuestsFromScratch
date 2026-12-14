# Skill 06 — оболочки и Android
Читать: SPEC §1(п.8),§6,§10; PORTING_MAP строки 06; якоря: разметка #home/#app/#main,
mobile #mnav/#sheet/#selbar, экспорт-модалка.
Шаги:
1. DesktopShell: home/editor, 3 колонки, topbar, хоткеи (Ctrl+Z/Y/S, Delete, Esc).
2. MobileShell: 5 табов, selbar, sheet-шторка (тап по блоку НЕ открывает свойства),
   safe-area, touch-цели ≥44.
3. Android head: MainActivity, иконки, TFM android, manifest permissions (storage не нужен).
4. ExportFlow: ПК — диалог сохранения ZIP/XML; Android: SAF create document;
   тексты путей из HTML-модалки экспорта.
DoD: запуск на win/linux-Desktop и android-эмуляторе/устройстве; 4 коммита.
Запрещено: писать в Android/data чужого пакета.
