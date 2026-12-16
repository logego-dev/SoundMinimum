# Sound Minimum v3.1.0

**[Русский](#русский) | [English](#english)**

![Sound Minimum v3.1.0](docs/screenshot-main.png)

---

## Русский

Лёгкий портативный мультимедиа- и аудиоплеер для сцены, мероприятий и повседневного использования (не требует установки / portable).  
Подходит для концертов, спектаклей, презентаций, конференций, видеотрансляций и фоновой музыки.

### Что нового в v3.1.0

- **Автокэширование файлов с флешки и Избранное**: при добавлении треков, видео, картинок, презентаций и заставок файлы автоматически копируются в локальный кэш `cache\` внутри папки программы — флешку можно безопасно извлечь сразу после добавления.
  - Файлы в **Избранном** (`cache\favorites\`) хранятся постоянно.
  - Остальные файлы (`cache\media\`) хранятся **45 дней** с момента последнего использования программой.
- **Громкость `25%–200%` (`100%` по умолчанию)**: индивидуальный ползунок громкости для каждого файла (по клику на колонку громкости или в окне настройки материала) с мягким лимитером без клиппинга и хрипов.
- **Отсечение фрагмента (Trim In / Trim Out)**: визуальный редактор начала и конца фрагмента для аудио и видео с предпрослушкой, установкой границ по текущей позиции и отображением отсечённых зон на прогресс-баре.
- **Надёжный двухэкранный режим и плавные переходы**: переработанный оверлей без мигания и перехвата фокуса, настраиваемая длительность «dip-to-black» перехода, безопасная работа при одном мониторе, живое мини-превью Экрана 2 в правой панели.
- **Нативный рендер PDF и обновлённый движок презентаций**: PDF-документы рендерятся постранично в Full HD без сторонних программ, PPTX/PPT/ODP конвертируются асинхронно с кэшированием слайдов в `cache\slides\`.
- **4 независимых профиля (`Ctrl+1..4`, `F2`) + экспорт/импорт `.smpack`**: каждый профиль хранит свой плейлист, фоновую музыку, медиа сцены и заставку; упаковка профиля со всеми медиафайлами в архив `.smpack` для переноса на другой ПК.
- **Всплывающие подсказки с отдельным выбором языка**: информативные подсказки при наведении на любые элементы управления с возможностью отключения и независимым выбором языка подсказок (например, интерфейс на английском, а подсказки на русском).
- **Улучшения интерфейса и эфира**: русский и английский интерфейс (переключатель `RU / EN` в Настройках и выбор языка в установщике), масштабирование `80%–200%`, Drag & Drop сортировка треков и медиа мышкой, плавное затухание при Стоп/Пауза, защита от случайного закрытия во время эфира.

### Горячие клавиши

| Клавиша | Действие |
|---|---|
| `Space` | Воспроизведение / Пауза |
| `←` / `→` | Предыдущий / Следующий трек |
| `↑` / `↓` | Переместить выбранный трек вверх / вниз |
| `PageUp` / `PageDown` | Предыдущий / Следующий слайд |
| `F2` | Настройки и переименование профилей |
| `Ctrl+1`..`Ctrl+4` | Быстрое переключение профилей 1–4 |
| `F10` | Панель предпросмотра слайдов вкл/выкл |
| `F11` | Экран 2 вкл/выкл |
| `B` | Блэкаут Экрана 2 |
| `Delete` | Удалить выбранный трек |
| `+` / `-` | Master-громкость |

### Варианты загрузки

В релизе **v3.1.0** доступны двуязычные установщики (`Русский` / `English`, с автоматическим обновлением поверх предыдущей установленной версии и сохранением профилей, избранного и кэша) и портативные архивы:

- **Установщики (Windows x64)**:
  1. `SoundMinimum-v3.1.0-win-x64-setup-auto.exe` — **Авто-установщик (рекомендуется)**: включает в себя `.NET 8 Desktop Runtime (x64)` (офлайн, без интернета) и устанавливает его автоматически только при отсутствии на ПК.
  2. `SoundMinimum-v3.1.0-win-x64-setup-standard.exe` — **Обычный установщик**: облегчённый пакет для ПК с уже установленным `.NET 8 Desktop Runtime`.
  3. `SoundMinimum-v3.1.0-win-x64-setup-standalone.exe` — **Standalone-установщик**: полностью автономный, не требует интернета и `.NET`.
- **Портативные архивы (без установки)**:
  4. `SoundMinimum-v3.1.0-win-x64-standalone.zip` — автономная сборка (не требует .NET).
  5. `SoundMinimum-v3.1.0-win-x64-portable.zip` — облегчённая сборка (требует .NET 8 Desktop Runtime).

---

## English

Lightweight portable multimedia and audio player for live stage, events, presentations, and everyday playback (no installation required in portable mode).  
Built for concerts, theatre, conferences, video projection, and background music.

### What's New in v3.1.0

- **Auto-Caching from USB & Favorites Retention**: adding tracks, videos, images, presentations, or splash screens automatically copies them into the local `cache\` folder inside the app directory — USB drives can be safely unplugged right away.
  - **Favorites** (`cache\favorites\`) are stored permanently.
  - Other cached media (`cache\media\`) is kept for **45 days** from the last time it was used.
- **Per-File Volume `25%–200%` (`100%` default)**: individual volume slider for every file (click the volume column or open track settings) with a soft limiter to prevent harsh clipping.
- **Segment Trimming (Trim In / Trim Out)**: visual start/end trim editor for both audio and video with segment audition preview, set-from-playhead buttons, and cut-zone indicators on the progress bar.
- **Reliable Dual-Screen Stage Display & Transitions**: non-focus-stealing transition overlay, configurable dip-to-black duration, single-monitor safety, and a live Stage Mini-Preview in the right panel.
- **Native PDF Renderer & Improved Presentation Engine**: renders all PDF pages at Full HD natively with zero external dependencies; PPTX/PPT/ODP convert asynchronously with persistent slide caching in `cache\slides\`.
- **4 Independent Profiles (`Ctrl+1..4`, `F2`) + `.smpack` Export/Import**: each profile stores its own playlist, background music, stage media, and default splash; package an entire profile with all media into a `.smpack` archive.
- **Hover Tooltips with Independent Language**: helpful hover tooltips across all controls with an enable/disable toggle and independent tooltip language (e.g. English UI with Russian tooltips).
- **UI & Live Safety Improvements**: bilingual `RU / EN` interface (switchable in Settings and selectable during installation), `80%–200%` UI scaling, drag-and-drop row reordering, soft fade-out on Stop/Pause, and on-air exit confirmation.

### Hotkeys

| Key | Action |
|---|---|
| `Space` | Play / Pause |
| `←` / `→` | Previous / Next track |
| `↑` / `↓` | Move selected track up / down |
| `PageUp` / `PageDown` | Previous / Next slide |
| `F2` | Settings & profile renaming |
| `Ctrl+1`..`Ctrl+4` | Switch profiles 1–4 |
| `F10` | Toggle slide preview grid |
| `F11` | Toggle Screen 2 |
| `B` | Blackout Screen 2 |
| `Delete` | Remove selected track |
| `+` / `-` | Master volume |

### Downloads

Release **v3.1.0** provides bilingual installers (`Russian` / `English`, supporting seamless in-place upgrades over previous installed versions while preserving profiles, favorites, and cache) and portable archives:

- **Installers (Windows x64)**:
  1. `SoundMinimum-v3.1.0-win-x64-setup-auto.exe` — **Auto Installer (recommended)**: bundles `.NET 8 Desktop Runtime (x64)` offline and installs it automatically only if missing on the PC.
  2. `SoundMinimum-v3.1.0-win-x64-setup-standard.exe` — **Standard Installer**: lightweight package for PCs that already have `.NET 8 Desktop Runtime`.
  3. `SoundMinimum-v3.1.0-win-x64-setup-standalone.exe` — **Standalone Installer**: fully self-contained, requires no internet and no `.NET`.
- **Portable Archives (no install required)**:
  4. `SoundMinimum-v3.1.0-win-x64-standalone.zip` — self-contained build (no .NET required).
  5. `SoundMinimum-v3.1.0-win-x64-portable.zip` — lightweight build (requires .NET 8 Desktop Runtime).

---

## История изменений (Changelog)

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
