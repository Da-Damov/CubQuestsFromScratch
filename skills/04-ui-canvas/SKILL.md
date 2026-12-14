# Skill 04 — холст, выделение, DnD
Читать: SPEC §1(п.7,9),§10; PORTING_MAP строки 04; якоря: renderCanvas, marquee-хендлеры,
updateDrop/showLineAt/asTick, mobile startTouchDrag/updateTouchDrop.
Шаги:
1. CanvasView: hat+chips, список блоков, canvas-tail, zoom=fontsize; инкрементальный рендер.
2. Selection: клик / ctrl+клик / marquee-рамка по пустому месту (additive с ctrl).
3. DragEngine (pointer, ПК): план цели, линия дропа, гистерезис 4-6px у границы,
   автоскролл у краёв, шаги ставятся между шагами (линия во всю ширину canvas),
   mouth/kids-зоны, multi-drag через topSelected.
4. DragEngine.Touch: long-press 320ms, ghost-клон, vibro 15ms, те же правила плана.
5. Collapse (chev) + перенос внутрь/наружу контейнеров по allowed реестра.
DoD: сценарии SPEC §10 «выделение/DnD» проходят мышью и пальцем; 5 коммитов.
Запрещено: HTML5/Ole DnD; отдельные реализации для ПК и Android.
