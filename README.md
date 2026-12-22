# Sound Minimum v3.2.1

**[Русский](#русский) | [English](#english)**

![Sound Minimum v3.2.1](docs/screenshot-main.png)

---

## Русский

Лёгкий портативный мультимедиа- и аудиоплеер для сцены, мероприятий и повседневного использования (не требует установки / portable).  
Подходит для концертов, спектаклей, презентаций, конференций, видеотрансляций и фоновой музыки.

### Что нового в v3.2.1

- **Исправление пропорций PPTX / PDF**: устранён баг с «сплющенными» по вертикали слайдами (`WithAspectRatio: true` в рендере PDF и пропорциональный расчёт высоты при экспорте через PowerPoint). Старый кэш слайдов автоматически пересобирается.
- **Видео только как звук (режим MP3)**: для любого видеофайла в плейлисте можно отключить картинку — клик прямо по бейджу `VID` / `MP3` в строке или галочка «Только звук (как MP3, без видео)» в настройках трека.
- **Бесшовное переключение профилей**: музыка (основной и фоновый плеер) и изображение на Экране 2 больше не останавливаются и не пропадают при переключении между профилями.
- **Общие избранные картинки для всех профилей (`♥`)**: отдельное избранное для изображений в правой панели — закреплённая картинка хранится постоянно в кэше и доступна сразу во всех профилях, при этом списки картинок и заставки каждого профиля остаются индивидуальными и сохраняются в `.smpack` (полная обратная совместимость).
- **Неограниченное число профилей и улучшенный плейлист (из v3.2.0)**: создание, переименование и удаление любых профилей (кнопка `+` в шапке, `‹`/`›` и колесо мыши при переполнении, ПКМ-меню, `Ctrl+1..9`), кнопка «поставить наверх» (`⤒`) в каждой строке трека, переключение кнопкой «Дальше» на выделенный кликом трек.
- **Чистое обновление в установщике (из v3.2.0)**: при обновлении поверх старой версии установщик аккуратно удаляет устаревшие файлы программы, сохраняя `projects\`, `cache\`, `backups\`, `master.json`, `favorites.json`, `*.smproj`, `*.smpack`.

### Горячие клавиши

| Клавиша | Действие |
|---|---|
| `Space` | Воспроизведение / Пауза |
| `←` / `→` | Предыдущий / Следующий трек |
| `↑` / `↓` | Переместить выбранный трек вверх / вниз |
| `PageUp` / `PageDown` | Предыдущий / Следующий слайд |
| `F2` | Настройки и переименование профилей |
| `Ctrl+1`..`Ctrl+9` | Быстрое переключение профилей 1–9 |
| `F10` | Панель предпросмотра слайдов вкл/выкл |
| `F11` | Экран 2 вкл/выкл |
| `B` | Блэкаут Экрана 2 |
| `Delete` | Удалить выбранный трек |
| `+` / `-` | Master-громкость |

### Варианты загрузки

В релизе **v3.2.1** доступны двуязычные установщики (`Русский` / `English`, с чистым обновлением поверх предыдущей установленной версии и сохранением проектов, профилей, избранного и кэша) и портативные архивы:

- **Установщики (Windows x64)**:
  1. `SoundMinimum-v3.2.1-win-x64-setup-auto.exe` — **Авто-установщик (рекомендуется)**: включает в себя `.NET 8 Desktop Runtime (x64)` (офлайн, без интернета) и устанавливает его автоматически только при отсутствии на ПК.
  2. `SoundMinimum-v3.2.1-win-x64-setup-standard.exe` — **Обычный установщик**: облегчённый пакет для ПК с уже установленным `.NET 8 Desktop Runtime`.
  3. `SoundMinimum-v3.2.1-win-x64-setup-standalone.exe` — **Standalone-установщик**: полностью автономный, не требует интернета и `.NET`.
- **Портативные архивы (без установки)**:
  4. `SoundMinimum-v3.2.1-win-x64-standalone.zip` — автономная сборка (не требует .NET).
  5. `SoundMinimum-v3.2.1-win-x64-portable.zip` — облегчённая сборка (требует .NET 8 Desktop Runtime).

---

## English

Lightweight portable multimedia and audio player for live stage, events, presentations, and everyday playback (no installation required in portable mode).  
Built for concerts, theatre, conferences, video projection, and background music.

### What's New in v3.2.1

- **PPTX / PDF Aspect Ratio Fix**: fixed vertically squashed slides (`WithAspectRatio: true` in PDF rendering and proportional height calculation during PowerPoint COM export). Old cached slides auto-rebuild.
- **Video Audio-Only Mode (MP3)**: disable video output on any video track to play it as audio only — click the `VID` / `MP3` badge directly in the playlist row or toggle "Audio only (as MP3, no video)" in Track Settings.
- **Seamless Profile Switching**: main audio, background music, and Screen 2 output stay alive uninterrupted when switching profiles.
- **Shared Stage Favorites (`♥`)**: separate image favorites pinned across all profiles (kept permanently in cache), while each profile preserves its own stage media list and default splash inside `.smpack` with full backward compatibility.
- **Unlimited Profiles & Playlist Upgrades (from v3.2.0)**: create, rename, and delete any number of profiles (`+` button, scrollable `‹`/`›` tabs, right-click menu, `Ctrl+1..9`), move-to-top button (`⤒`) on every row, and Next switches directly to the single-clicked selected track.
- **Clean Installer Upgrade (from v3.2.0)**: removes stale old app files before installing the update while keeping `projects\`, `cache\`, `backups\`, `master.json`, `favorites.json`, `*.smproj`, and `*.smpack`.

### Hotkeys

| Key | Action |
|---|---|
| `Space` | Play / Pause |
| `←` / `→` | Previous / Next track |
| `↑` / `↓` | Move selected track up / down |
| `PageUp` / `PageDown` | Previous / Next slide |
| `F2` | Settings & profile renaming |
| `Ctrl+1`..`Ctrl+9` | Switch profiles 1–9 |
| `F10` | Toggle slide preview grid |
| `F11` | Toggle Screen 2 |
| `B` | Blackout Screen 2 |
| `Delete` | Remove selected track |
| `+` / `-` | Master volume |

### Downloads

Release **v3.2.1** provides bilingual installers (`Russian` / `English`, supporting clean upgrades over previous installed versions while preserving projects, profiles, favorites, and cache) and portable archives:

- **Installers (Windows x64)**:
  1. `SoundMinimum-v3.2.1-win-x64-setup-auto.exe` — **Auto Installer (recommended)**: bundles `.NET 8 Desktop Runtime (x64)` offline and installs it automatically only if missing on the PC.
  2. `SoundMinimum-v3.2.1-win-x64-setup-standard.exe` — **Standard Installer**: lightweight package for PCs that already have `.NET 8 Desktop Runtime`.
  3. `SoundMinimum-v3.2.1-win-x64-setup-standalone.exe` — **Standalone Installer**: fully self-contained, requires no internet and no `.NET`.
- **Portable Archives (no install required)**:
  4. `SoundMinimum-v3.2.1-win-x64-standalone.zip` — self-contained build (no .NET required).
  5. `SoundMinimum-v3.2.1-win-x64-portable.zip` — lightweight build (requires .NET 8 Desktop Runtime).

---

## История изменений (Changelog)

### v3.2.1
**Русский:**
- Исправлены пропорции слайдов PPTX / PDF (`WithAspectRatio: true` + пропорциональная высота при экспорте через PowerPoint, авто-пересборка старого кэша слайдов).
- Добавлен режим «Только звук (как MP3)» для видеофайлов: клик по бейджу `VID`/`MP3` в строке плейлиста или чекбокс в настройках трека.
- Бесшовное переключение профилей: музыка (основной и фоновый плеер) и картинка на Экране 2 не останавливаются и не пропадают при смене профиля.
- Отдельное избранное для картинок (`♥`): закреплённые изображения хранятся постоянно и доступны сразу во всех профилях; списки медиа и заставки каждого профиля остаются независимыми и обратно совместимыми.

**English:**
- Fixed PPTX / PDF slide aspect ratio (`WithAspectRatio: true` + proportional PowerPoint COM export height, automatic rebuild of old squashed slide caches).
- Added audio-only (MP3) mode for video tracks: toggle directly via the `VID`/`MP3` badge in the playlist row or in Track Settings.
- Seamless profile switching: main audio, background music, and Screen 2 display keep running uninterrupted when switching profiles.
- Separate shared image favorites (`♥`): pinned images are kept permanently and visible across all profiles while per-profile stage media and splashes stay independent and backward-compatible.

### v3.2.0
**Русский:**
- Убрано ограничение в 4 профиля: кнопка `+` в шапке, прокрутка вкладок (`‹`/`›` и колесо мыши), двойной клик для переименования, ПКМ-меню (переименовать / экспорт `.smpack` / удалить), горячие клавиши `Ctrl+1..9`, список профилей в Настройках с выбором импорта (новый или замена).
- Добавлена кнопка «поставить наверх» (`⤒`) в каждой строке плейлиста.
- Одиночный клик выделяет трек, а кнопка «Дальше» (`⏭` / `→`) и `AutoPlay` переключают на него.
- Чистое обновление в установщике: удаление устаревших файлов программы на шаге `ssInstall` с сохранением проектов, профилей, избранного и кэша.

**English:**
- Removed the 4-profile limit: `+` button in titlebar, scrollable tabs (`‹`/`›` and mouse wheel), double-click rename, right-click menu (rename / export `.smpack` / delete), `Ctrl+1..9` hotkeys, and full profile manager in Settings with import-as-new or overwrite choice.
- Added move-to-top (`⤒`) button on every playlist row.
- Single-click selects a track and Next (`⏭` / `→`) / `AutoPlay` switches directly to it.
- Clean installer upgrade: removes stale old program files during `ssInstall` while preserving projects, profiles, favorites, and cache.

### v3.1.0
**Русский:**
- Всплывающие подсказки при наведении на все элементы управления с возможностью отключения в Настройках.
- Независимый выбор языка подсказок (по умолчанию как язык интерфейса, либо отдельно `RU` / `EN` — например, английский интерфейс и русские подсказки).
- Единая геометрия хитбоксов для `RU` и `EN` локализаций и всех масштабов интерфейса.
- Обновлены двуязычные установщики (`Auto`, `Standard`, `Standalone`) и портативные архивы.

**English:**
- Hover tooltips across all controls with an enable/disable toggle in Settings.
- Independent tooltip language setting (matches UI by default, or `RU` / `EN` separately — e.g. English UI with Russian tooltips).
- Unified hitbox geometry across `RU` and `EN` localizations and all UI scales.
- Updated bilingual installers (`Auto`, `Standard`, `Standalone`) and portable archives.

### v3.0.0
**Русский:**
- Выход из беты, стабильный релиз на русском языке по умолчанию + переключатель `RU / EN` в Настройках.
- Автокэширование всех добавляемых файлов в папку программы (`cache\media\` — 45 дней с последнего использования; `cache\favorites\` — навсегда), безопасное извлечение флешки сразу после импорта.
- Громкость `25%–200%` (`100%` по умолчанию) с мягким лимитером и отдельным ползунком для каждого файла.
- Редактор обрезки фрагментов (`Trim In / Trim Out`) для аудио и видео с предпрослушкой и отметками на прогресс-баре.
- Починены кроссфейд, зацикливание, прогресс-бар (включая видео на паузе), двухэкранный режим (без перехвата фокуса, безопасный старт на 1 мониторе) и живое мини-превью Экрана 2.
- Нативный постраничный рендер PDF в Full HD, асинхронный конвертер PPTX/PPT/ODP с кэшем слайдов, 4 полноценных профиля (`Ctrl+1..4`, `F2`) + экспорт/импорт `.smpack`.
- Добавлены 3 двуязычных установщика (`Auto` со встроенным .NET 8, `Standard`, `Standalone`) с обновлением поверх прошлой версии.

**English:**
- Stable release with Russian UI by default + `RU / EN` switcher in Settings.
- Auto-caching of all added media inside the app folder (`cache\media\` kept 45 days from last use; `cache\favorites\` kept permanently) for immediate USB drive removal.
- Per-file volume `25%–200%` (`100%` default) with a soft limiter and inline slider popup.
- Visual segment trimmer (`Trim In / Trim Out`) for audio and video with preview and progress-bar markers.
- Fixed crossfade, looping, progress bar (including paused video), dual-screen transitions (non-focus-stealing, single-monitor safe), and live Stage Mini-Preview.
- Native Full HD PDF renderer, async PPTX/PPT/ODP conversion with slide cache, 4 full profiles (`Ctrl+1..4`, `F2`) + `.smpack` export/import.
- Added 3 bilingual installers (`Auto` with bundled .NET 8, `Standard`, `Standalone`) supporting in-place upgrades.

### v2.0.0
**Русский:**
- 4 переключаемых профиля (`Ctrl+1..4`, `F2`), второй экран / Сцена (`StageDisplayForm`), вывод видео со звуком из левого плейлиста с приоритетом над фоном.
- Движок LibVLC для видео любых форматов, панель предпросмотра слайдов (`F10`), транспорт правой панели, плавные переходы «dip-to-black», масштабирование интерфейса `80%–200%`.

**English:**
- 4 switchable profiles (`Ctrl+1..4`, `F2`), Stage Display (Screen 2), priority video-with-audio playback from the main playlist.
- LibVLC engine for all video codecs, slide preview grid (`F10`), stage transport controls, dip-to-black transitions, `80%–200%` UI scaling.

### v1.0.0
**Русский:**
- Первый релиз: основной и фоновый аудиоплейлисты, режимы взаимодействия фона и звуков, кроссфейд, зацикливание, избранное, вывод на несколько аудиоустройств, управление проектами и бэкапами.

**English:**
- Initial release: main & background audio playlists, background interaction modes, crossfade, loop, favorites, multi-device audio output, project manager and backups.

---

## Building from Source

```bash
dotnet build -c Release
```

Publish self-contained build:
```bash
dotnet publish -c Release -r win-x64 --self-contained true
```

## License

Sound Minimum License — free for non-commercial use.  
Repository: [https://github.com/logego-dev/SoundMinimum](https://github.com/logego-dev/SoundMinimum)
