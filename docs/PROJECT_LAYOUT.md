# PROJECT_LAYOUT — каркас репозитория (аудит скилла 01)

Ветка работы: `slop`. Ветки `main`/`master` не трогаем, rebase опубликованных
коммитов запрещён. Имена проектов шаблона Avalonia менять нельзя.

## 1. Проекты и целевые платформы

| Проект | Путь | TFM | Назначение |
|---|---|---|---|
| `CubQuestsFromScratch` | `src/CubQuestsFromScratch/` | `net11.0` | общее ядро + UI (Avalonia Resource `Assets/**`) |
| `CubQuestsFromScratch.Desktop` | `src/CubQuestsFromScratch.Desktop/` | `net11.0` | точка входа ПК (`WinExe`, `StartWithClassicDesktopLifetime`) |
| `CubQuestsFromScratch.Android` | `src/CubQuestsFromScratch.Android/` | `net11.0-android` | точка входа Android (`SupportedOSPlatformVersion=24`, APK) |

Решение: `CubQuestsFromScratch.slnx` (новый формат solution, без `.sln`).
Пакеты — централизованно в `Directory.Packages.props` (`ManagePackageVersionsCentrally`).

## 2. Версии (по факту аудита)

- .NET SDK: `11.0.100` (установлен также `10.0.404`).
- Avalonia: **12.2.0** (`Avalonia`, `Avalonia.Desktop`, `Avalonia.Android`,
  `Avalonia.Themes.Fluent2`, `Avalonia.Fonts.Inter`; версии держим синхронно).
- CommunityToolkit.Mvvm: `8.4.2`.
- AvaloniaUI.DiagnosticsSupport: `2.2.3` (только Debug, в Release исключён).
- Xamarin.AndroidX.Core.SplashScreen: `1.2.0.2`.
- Android workload: `android 37.2.31/11.0.100`, источник `SDK 11.0.100`
  (`dotnet workload list`).
- Тема шаблона: `Fluent2Theme`, `RequestedThemeVariant="Default"`.

## 3. Среда сборки Android

- `ANDROID_HOME`/`ANDROID_SDK_ROOT` указывают на `/opt/android-sdk`;
  в нём есть `build-tools/37.0.0`, но каталог `platforms/` пуст.
- Workload `net11.0-android` (Android SDK Tools 37.2.31) требует
  `platforms/android-37.0/android.jar`. Без него сборка Android падает
  с `XA5207`; это подготовка SDK, а не дефект репозитория.
- Для локальной проверки платформа ставится в пользовательский SDK и
  подключается переменными окружения:
  `ANDROID_HOME=$HOME/android-sdk ANDROID_SDK_ROOT=$HOME/android-sdk`.
  В репозиторий путь к SDK не прописывается.
- Проверено скиллом 01: `platform-37.0_r02.zip` (sha1
  `ed8ebf7f8822a4de5686d427f237d2fa30ff7410`) распакован в
  `$HOME/android-sdk/platforms/android-37.0`, после чего `dotnet build
  CubQuestsFromScratch.slnx` проходит: 0 ошибок, 0 предупреждений.

## 4. Данные и справочники

- `data/registry.xml` — реестр тегов (элемент атрибутов `<attribute>`, не `<attr>`).
- `data/dictionaries/*.json` — табличные словари (контракт SPEC §4):
  `colors_text`, `items`, `mobs`, `npcs`, `pets`, `recipes`, `spawner_colors`,
  `sprites`, `ui_ids`.
- Пользовательские проекты — JSON в app-data (SPEC §6), не в репозитории.
- `reference/GigaListBS-10 (2).xlsx` — исходник словарей (конвертер появится позже,
  в этом скилле не трогаем).

## 5. Референс и фикстуры

- `reference/questforge-desktop.html` (~146 КиБ) — источник истины по логике/дизайну ПК.
- `reference/questforge-mobile.html` (~139 КиБ) — мобильный макет.
- `reference/fixtures/`: `DailyViking.xml`, `MyQuest.xml`, `WarriorFirstQuest.xml`.
- Читать HTML только якорными диапазонами по `docs/PORTING_MAP.md` (50–150 строк).

## 6. Ассеты

- `src/CubQuestsFromScratch/Assets/` — общие `AvaloniaResource` (иконки, шрифты).
- `src/CubQuestsFromScratch/Assets/Fonts/` — Inter, JetBrains Mono,
  Symbols Nerd Font (Symbols Only), лицензии — в
  `src/CubQuestsFromScratch/Assets/licenses/`.
- Шрифты: Inter — основной текст (кириллица), JetBrains Mono — код/XML,
  Symbols Nerd Font Mono — иконки тегов (SPEC §1.1).

## 7. Каркас папок

```
data/dictionaries/   справочники JSON
docs/                SPEC, PORTING_MAP, PROJECT_LAYOUT
reference/           HTML-макеты, фикстуры, xlsx
scripts/             build-all.sh, push-slop.sh, sign-android.sh
src/                 общий проект + Desktop + Android
tests/               каталог тестов (проект появится в следующих скиллах)
```

## 8. Команды

```bash
# без полного Android SDK (нет platforms/android-37.0) — см. §3:
ANDROID_HOME=$HOME/android-sdk ANDROID_SDK_ROOT=$HOME/android-sdk \
  dotnet build CubQuestsFromScratch.slnx        # вся solution
dotnet build src/CubQuestsFromScratch.Desktop   # только ПК
./scripts/build-all.sh                          # publish win/linux/android
./scripts/push-slop.sh "<сообщение>"            # коммит + push в slop
```

DoD скилла: `dotnet build` без новых warning; данные — только из `data/*`;
пользовательские строки — русские 1:1 из HTML.
