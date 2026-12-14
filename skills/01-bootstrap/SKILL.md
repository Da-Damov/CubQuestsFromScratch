# Skill 01 — bootstrap
Цель: подготовить репозиторий к порту, ничего не сломав.
Читать: AGENTS.md, docs/SPEC.md §1/§2, docs/PROJECT_LAYOUT.md (если есть), csproj-файлы репо.
Шаги:
1. `git checkout slop`. Убедиться, что ветка существует (не создавать).
2. Аудит шаблона Avalonia: имена проектов/TFM/версия Avalonia/android-workload
   (`dotnet workload list`). Записать в docs/PROJECT_LAYOUT.md.
   Стоп-условие AGENTS.md сработает, если workload android отсутствует для TFM.
3. Проверить наличие reference/*.html и reference/fixtures/*.xml; если нет — стоп, доложить.
4. Шрифты: Inter, JetBrainsMono, Symbols-2048-em Nerd Font → src/*/Assets/Fonts + лицензии.
   Нет возможности скачать — PENDING + системный fallback с warning в коммите.
5. Каркас папок: data/dictionaries (уже есть файлы), docs, scripts, tests.
DoD: PROJECT_LAYOUT.md заполнен; сборка шаблона зелёная; 3 коммита запушены в slop.
Запрещено: менять имена проектов шаблона; читать HTML.
