# Skill 03 — блоки и темы (Avalonia)
Читать: SPEC §1(п.1-6),§2,§3; PORTING_MAP строки 03; якоря HTML: TINT, :root, paintText,
blkHTML, clip-path, .tawrap, cpMove.
Шаги:
1. Themes: два ResourceDictionary из :root/light; шрифтовые ресурсы (Nerd Symbols для иконок).
2. BlockSilhouette: Control с Clip=StreamGeometry (точки из Core.Geometry),
   Stroke-обводка 3.2 при selected, полосы 135° в Render для auto-opt, tint из TagTint.
3. BlockSimple/BlockContainer/BlockSoft по blkHTML (soft = текст+children, mouth-margin 14).
4. ColoredText: Inlines по regex paintText; неэкранированное [-] игнорировать.
5. ColoredTextEditor: авто-рост, overlay (TextBlock позади, TextBox прозрачный спереди),
   синхронизация невозможна по скроллу — скролла нет (SPEC §1 п.6).
6. HsvPicker: sv+hue+hex+presets; hue не сбрасывается при s=0,v=0 (баг HTML исправлен по SPEC).
7. Иконки: глифы Nerd Symbols вместо emoji-символов HTML (таблица соответствия в коммите).
DoD: визуальный прогон: все категории блоков рендерятся, пазы стыкуются, select-outline
повторяет силуэт; 7 коммитов.
Запрещено: emoji в UI; хардкод цветов мимо Themes/TagTint.
