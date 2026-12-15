# SPEC — решения, контракты данных, дельты правил

## 1. Отклонения от HTML (ADR, финальные)
1. Иконки — Nerd Fonts «Symbols Only» (монохром, avares-ресурс), не emoji и не рисованные Path.
   Основной текст — Inter (кириллица), код/XML — JetBrains Mono. Лицензии в assets/licenses/.
2. clip-path → `Visual.Clip = StreamGeometry` (точки полигонов 1:1 из CSS).
3. Обводка выделения → тот же Geometry со Stroke 3.2px (≈1.6px наружу), не drop-shadow.
4. Полоски авто-опции → отрисовка линий 135° в Render() под клипом силуэта.
5. hover/color-mix → предрасчёт цвета в C# (mix с #fff 11%/12%).
6. Цветной редактор текста → авто-растущее поле БЕЗ внутреннего скролла:
   TextBlock(Inlines) позади + TextBox с прозрачным текстом поверх, метрики идентичны.
7. DnD — единый pointer-движек на ПК и Android (ghost-клон, long-press 320ms на тач).
   HTML5 DnD не использовать.
8. Экспорт на Android — SAF (create document), не путь Android/data (scoped storage).
9. Рендер холста инкрементальный: пересобирается только затронутая ветка блоков.
10. Атрибут `end` у option УДАЛЁН. Тег `<close/>` ДОБАВЛЕН (act/node/s, ребёнок option).
11. `<info>` — ровно один на шаг (больше — ошибка). Заголовок гл.10 гайда («множество») неверен.
12. `<breakblock>` — только атрибут `type` (`type="any"` = любой блок; «any» валиден без словаря).
13. `<replace>/<append>` вне шаблонного шага — предупреждение, не ошибка.
14. `look/walk/jump` — дефолт check=0.25 (per-tag).
15. NPC-имена — по гайду: MalePeasant/FemalePeasant (лист NPC в xlsx устарел). Fuza добавлен без пометок.
16. Достижения не грузятся (ни один тег не использует).
17. Лишние колонки рецептов (Блокировка/Скрыт/Время/Цена) игнорируются.
18. TFM: net11.0 / net11.0-android (SDK пользователя .NET 11). Avalonia-версию фиксирует скилл 01 по факту.
19. `data` полиморфна (см. §7), отдельного справочника типов НЕ заводим.

## 2. Геометрия блоков (константы для Core и тестов)
Брать 1:1 из CSS `.blk{...}` и clip-path полигонов desktop-HTML. Значения:
nd=7 th=9 itd=9 ind=7 a=16 b=42 k=5 corner=3 head=36 foot=20 spine=14
mouth-left=14 step-gap=10 overlap=0.5 tab-slope=5.7/0.7
fam-param: a=52 b=78; in-param: ia=52 ib=78; ta=20+ia tb=20+ib
zoom меняет ТОЛЬКО font-size, геометрию — нет.
Тест-вектор (simple, fam=node, W=100,H=40, все пазы):
(0,3)(3,0)(16,0)(21,7)(37,7)(42,0)(97,0)(100,3)(100,28)(97,31)(42.7,31)
(36.3,40)(21.7,40)(15.3,31)(3,31)(0,28)

## 3. Токены/темы
Цвета, радиусы, тени — из `:root` и `[data-theme="light"]` desktop-HTML, 1:1.
Индивидуальные оттенки тегов — карта `TINT` из HTML (авто-опция остаётся классом .auto-opt).

## 4. Контракт словарей (табличный JSON)
{"title":str,"notes":[{"placement","level","text"}],"columns":[str...],"rows":[{col:val}...]}
Правила загрузчика:
- Trim ключей, значений, columns. Регистр колонок игнорировать.
- Синонимы: «русский перевод|русское название» → ru; «системное имя» → name;
  «номер|внутренний номер» → id (число).
- Мусор-строки пропускать: name пуст/равен заголовку/содержит «---»/дублирует note-текст.
- Дедуп по name; при дубле ru показывать оба варианта в пикере.
- rows[].id — int; остальные значения — string.
- notes → баннер словаря в UI (level warning/info).
- RU=="???" — строку пропускать (PetCommand).

## 5. Контракт реестра (data/registry.xml)
<tag name ru category family kind [text="true"] [condition="..."]>
  <description>…</description>
  <attribute key ru type [required] [default] [placeholder] [list] [options="a|b"]/>…
  <allowed>tag1 tag2…</allowed>
Элемент атрибутов — именно <attribute>. type ∈ text|number|decimal|select|item|mob|npc|
recipe|quest|step|ui|color|sprite. family ∈ step|node|cond|param. kind ∈ s|c.
category — ключ палитры/цвета. Добавить тег close (act/node/s, allowed в option).
Атрибута end у option нет.

## 6. Формат проекта (app-data JSON)
{projects:[{id,name,modified,tree:[node]}],pid,qid,theme}
node(folder)={id,type:"folder",name,children[]}
node(quest)={id,type:"quest",file,title,npc,daily,gate:{quest,step}|null,steps:[block]}
block={id,tag,attrs{},children[],text}
autosave debounce 250ms; undo/redo — снапшоты JSON, стек 60.

## 7. Семантика data
- 0..63 — цвет блока (RYB-структура; цвета ТОЛЬКО из таблицы spawner_colors.json,
  формулу из colors.md для вычисления цвета НЕ использовать).
- Любое число — номер моба (спавнеры), диапазон ограничен mobs.json.
- UI: числовое поле + кнопки «Цвет» (сетка 8×8) и «Моб» (поиск «номер · ru (name)»);
  под полем обе интерпретации одновременно.
- Валидатор: data>63 И нет моба с таким номером → warning. ≤63 → всегда валидно.

## 8. Валидатор
База правил — функция validate() desktop-HTML, перенос 1:1 включая RU-тексты.
Сверху дельты: §1 п.10–14 + «имя не найдено в словаре → warning» + §7 +
«>1 info в шаге → error» + «close разрешён только в option» +
«type="any" у breakblock валиден без словаря».

## 9. PENDING (журнал вопросов/стопов)
- [ ] Цвета (Текст): листа нет → colors_text.json из гайда, помечен непроверенным.
- [ ] Рецепты type=Player: листа нет → пару name+type для Player не проверять (info).
- [ ] ui_ids, sprites: ждут разработчика (стабы из гайда).
- [ ] Демо-проект seed НЕ проходит HTML validate(): `<row>` в реестре не разрешает
  `<reward>` (2 ошибки в MyQuest.xml), пустой шаг `#end` у WarriorFirstQuest — warn.
  Требование скилла 02 «проблем демо-проекта пуст» невыполнимо без правки seed/
  `row.allowed`; перенесено 1:1, тест фиксирует эти 3 проблемы. Нужно решение.
- [ ] Проверка имён по словарям включена только для NPC (`npc` квеста, `speak.npc`):
  items/mobs/recipes/ui/sprites в репо — фрагменты, проверка даёт ложные warning на
  демо. Включить полностью после scripts/xlsx2json.
- [ ] Боссы: HTML-константа BOSSES вынесена в `data/bosses.txt` (8 имён), чтобы не
  хардкодить мобов в Core. Подтвердить или заменить данными разработчика.
- [ ] `data/registry.xml`: у `option.allowed` восстановлен `delay` (при переносе он был
  заменён на `close`); теперь список = HTML + close. Тест паритета в RegistryTests.
- [ ] `reference/fixtures/*.xml` перегенерированы по HTML seed+nodeXML (см. коммит
  «02-core/fixtures»): seed-текст «его», порядок #end, двойной отступ детей у
  текстовых контейнеров, без финального перевода строки.
- [ ] `data/spawner_colors.json`: строк нет колонки `name` → `DictionarySet` (SPEC §4)
  пропускает все строки (name пуст), таблица не загружается. Блокирует data-пикер
  инспектора (скейл 05, шаг 3): нужна правка формата данных (добавить `name` или
  изменить правило пропуска) — решение.
- [ ] Android: `data/**` копируется в output как Content, но в APK попадёт только
  после настройки упаковки (AndroidAsset) в скилле 06. На ПК DataPaths работает.
(заполняется агентами по правилам AGENTS.md)

## 10. Чек-лист паритета (проходится в скилле 07)
Темы/свет; home-экран (поиск, сортировки, rename/dup/delete+undo); дерево (fold, dnd, rename,
move-модалка); холст (hat, chips, zoom, tail); блоки (силуэты, пазы, выступы, полоски авто,
tint, hover, select-outline, collapse); выделение (клик, ctrl, marquee, multi-drag);
DnD (линия, гистерезис, автоскролл, mouth-зоны, шаги между шагами, тач long-press);
палитра (формы, легенда, контекст, sys-шаги); инспектор (все поля, seg option/reward,
цветной редактор, HSV-пикер hue-стойкость, групповые действия); XML-таб (подсветка, copy,
пустые строки между step); проблемы (goto); реестр (теги/гайд/скачивание); экспорт
(ZIP-дерево, XML, SAF на Android); undo/redo/hotkeys/Delete/Esc; тосты с undo.
