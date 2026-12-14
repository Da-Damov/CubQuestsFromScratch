# Шрифты

Файлы положены в `src/CubQuestsFromScratch/Assets/Fonts/` и включаются в сборку
как `AvaloniaResource` (`Assets/**`). Лицензии — в `Assets/licenses/`.

| Файлы | Версия | Источник | Лицензия |
|---|---|---|---|
| `Inter-Regular.ttf`, `Inter-Medium.ttf`, `Inter-SemiBold.ttf`, `Inter-Bold.ttf` | 4.1 | https://github.com/rsms/inter/releases/download/v4.1/Inter-4.1.zip (`extras/ttf/`) | `Assets/licenses/Inter-LICENSE.txt` (SIL OFL 1.1) |
| `JetBrainsMono-Regular.ttf`, `JetBrainsMono-Medium.ttf`, `JetBrainsMono-Bold.ttf` | 2.304 | https://github.com/JetBrains/JetBrainsMono/releases/download/v2.304/JetBrainsMono-2.304.zip (`fonts/ttf/`) | `Assets/licenses/JetBrainsMono-OFL.txt` (SIL OFL 1.1) |
| `SymbolsNerdFontMono-Regular.ttf` | 3.4.0 (Symbols Only) | https://github.com/ryanoasis/nerd-fonts/releases/download/v3.4.0/NerdFontsSymbolsOnly.zip | `Assets/licenses/NerdFontsSymbolsOnly-LICENSE.txt` (MIT) |

Назначение (SPEC §1.1): Inter — основной текст (кириллица); JetBrains Mono —
код/XML; Symbols Nerd Font Mono — монохромные иконки тегов (не emoji, не Path).

Подключение в Avalonia (например, в ресурсах приложения):

```xml
<FontFamily x:Key="Inter">avares://CubQuestsFromScratch/Assets/Fonts#Inter</FontFamily>
<FontFamily x:Key="JetBrainsMono">avares://CubQuestsFromScratch/Assets/Fonts#JetBrains Mono</FontFamily>
<FontFamily x:Key="Symbols">avares://CubQuestsFromScratch/Assets/Fonts#Symbols Nerd Font Mono</FontFamily>
```
