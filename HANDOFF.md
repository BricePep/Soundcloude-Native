# SC Native — Handoff для следующего агента

## Привет!

Ты работаешь над **SC Native** — десктопным WPF-клиентом для SoundCloud. Проект на .NET 8, C#, WPF. Владелец — BricePep (пользователь). Он вернётся позже, а пока ты ведёшь проект.

---

## Как общаться с пользователем

- **Язык:** Пользователь пишет на русском (иногда с английскими терминами). Отвечай на русском.
- **Стиль:** Кратко, по делу. Без воды. Пользователь ценит скорость.
- **Инициатива:** Если видишь баг — фикси. Если видишь, что можно улучшить — делай. Пользователь любит когда делают, а не спрашивают.
- **Коммиты:** Делай атомарные коммиты с понятными сообщениями. Не пуш без запроса.
- **Формат коммита:** `Краткое описание что сделано` + стандартный Devin co-author trailer.

---

## Структура проекта

```
D:\My soundcloud\SoundCloudClient\
├── SoundCloudClient/          ← Основное приложение (WPF, .NET 8)
│   ├── MainWindow.xaml        ← Весь UI (~1840 строк)
│   ├── MainWindow.xaml.cs     ← Вся логика (~4880 строк)
│   ├── SoundCloudService.cs   ← SoundCloud API v2
│   ├── LocalLibrary.cs        ← Локальное хранилище
│   ├── EqSampleProvider.cs    ← 10-полосный эквалайзер
│   ├── LyricsService.cs       ← LRCLIB API
│   ├── LyricsCacheService.cs  ← Кеш текстов
│   ├── GroqService.cs         ← Groq AI рекомендации
│   ├── RecommendationService.cs ← Fallback-рекомендации
│   ├── HotkeyService.cs       ← Глобальные хоткеи (Win32 RegisterHotKey)
│   ├── DiscordRpcService.cs   ← Discord RPC (отключён)
│   ├── App.xaml.cs            ← Single-instance mutex + splash
│   └── Resources/             ← Иконки
├── Uninstaller/               ← Кастомный деинсталлер (WPF)
├── Installer/                 ← Бывший WPF-инсталлер (только Resources/Payload)
├── setup.nsi                  ← NSIS-скрипт установщика
├── build-release.bat          ← Скрипт сборки релиза
├── ReleaseOutput/             ← Готовый SCNativeSetup.exe
├── docs/                      ← Landing page (Cloudflare Pages)
├── next_session.md            ← Старая документация (много устарело)
└── HANDOFF.md                 ← Этот файл
```

**Git remote:** `https://github.com/BricePep/Soundcloude-Native.git`
**Branch:** `main`

---

## Как собрать

### Обычная сборка (для проверки)
```bash
cd "D:\My soundcloud\SoundCloudClient"
taskkill /F /IM SoundCloudClient.exe 2>/dev/null  # если запущен
dotnet build
```
Ошибки компиляции = `error CS` или `error MC`. Предупреждения (warning) можно игнорировать.

### Release-сборка (setup.exe)
```bash
cd "D:\My soundcloud\SoundCloudClient"
cmd //c build-release.bat
```
Результат: `ReleaseOutput\SCNativeSetup.exe` (~50 МБ)

**Важно:** Если процесс `SoundCloudClient.exe` запущен, сборка упадёт на этапе копирования. Сначала убей процесс.

---

## Что было сделано в последних сессиях

### Сессия 7 (предыдущая) — 9 багов + 5 фич
- Single-instance (Mutex + EventWaitHandle)
- Like button скрыт на плейлистах
- Search border accent on focus
- Custom theme preview обновляется
- Seekbar thumb snap fix (200ms delay)
- Toggle debounce (150ms + smooth dot animation)
- RoundedTextBox style
- Maximize gaps fix (CornerRadius=0)
- Repeat hotkey (Ctrl+R)
- Volume icon click = mute
- Unsaved settings warning
- Wallpaper preview with blur/darken
- Karaoke mode (позже заменён на орбы)

### Сессия 8 (текущая) — Рефакторинг + фиксы
- **Орбы вместо караоке:** 4 больших оранжевых эллипса по краям, BlurEffect 120-160px, медленный дрейф 20-35px
- **Полноэкранный режим:** Window.Background непрозрачный при максимизации (убирает закруглённые углы)
- **Масштабирование шапки текстов:** ScaleTransform 1.25x при максимизации
- **Плавнее анимация подсветки:** CubicEase EaseOut, 500ms/450ms
- **Баг/Идея кнопки:** Текст скрывается при сворачивании сайдбара, остаются иконки
- **Бинды хоткеев:** SaveSettings теперь использует _hotkeyBindings вместо _hotkeys.Bindings (последний мог быть пустым)
- **Кастомный диалог несохранённых настроек:** Вместо MessageBox — стильный overlay с Save/Discard/Cancel. Показывается и при выходе из вкладки настроек
- **SaveSettings при PlayTrack:** Навигационный контекст сохраняется при переключении трека

---

## Известные проблемы / TODO

### Критичные
1. **Файлы исчезают после установки** — Касперский "Откат изменений" молча удаляет файлы от unsigned exe. Решение: подписать exe (signtool) или добавить исключения в Касперский
2. **Setup.exe уже собран** — `ReleaseOutput\SCNativeSetup.exe` (~50 МБ). Готов к пушу

### Средние
3. **Groq API Key захардкожен** в GroqService.cs — вынести в настройки
4. **DiscordRichPresence пакет** в csproj, но RPC отключён — можно удалить
5. **LyricsWindow.xaml/.cs** — не используется, можно удалить
6. **SettingsWindow.xaml/.cs** — не используется, можно удалить
7. **Heart animation** — AnimateHeartPulse ищет ScaleTransform по имени внутри ControlTemplate, может не работать

### Мелкие
8. **BugReportDialog** — Webhook URL захардкожен
9. **Download track** — сохраняет как MP3, но SoundCloud может отдать HLS
10. **build-release.bat** — не работает из-за пробела в пути "D:\My soundcloud\...". Нужно запускать makensis вручную или через junction (в батнике уже есть junction на C:\SCBuild)

---

## Архитектура ключевых систем

### Настройки (settings.json)
- **Путь:** `%LocalAppData%\MusicBox\settings.json`
- **SaveSettings()** — вызывается из многих мест, сохраняет всё: токен, цвета, громкость, EQ, хоткеи, профиль, repeat, shuffle, etc.
- **LoadSettings()** — вызывается в конструкторе MainWindow
- **_settingsDirty** — флаг несохранённых изменений. Кастомный диалог показывает Save/Discard/Cancel
- **SettingsApply_Click()** — применяет изменения (тема, акцент, фон) и сбрасывает _settingsDirty

### Хоткеи
- **HotkeyService** — Win32 RegisterHotKey/UnregisterHotKey
- **_hotkeyBindings** — словарь action→HotkeyBinding (используется для сохранения)
- **_hotkeys.Bindings** — словарь внутри HotkeyService (может быть пустым при ошибке RegisterHotKey)
- **SaveSettings сохраняет из _hotkeyBindings** (не из _hotkeys.Bindings!)
- **RegisterDefaultHotkeys** — заполняет _hotkeyBindings и регистрирует в _hotkeys

### Навигация
- **_currentNavSection** — "home", "search", "likes", "library", "settings"
- **_currentPlaylistName** — имя открытого плейлиста (null если не в плейлисте)
- **HideSettingsPanel()** — возвращает bool, false = пользователь отменил (unsaved dialog)
- **Все Nav*_Click** — проверяют результат HideSettingsPanel()

### Плеер
- **NAudio** — MediaFoundationReader → EqSampleProvider → WaveOutEvent
- **_playTrackId** — защита от двойного воспроизведения
- **_playbackQueue + _playbackQueueIndex** — очередь воспроизведения
- **_isAutoNext** — флаг автоперехода (не перезаписывает очередь)
- **SaveSettings() вызывается в PlayTrack** — сохраняет контекст

### Орбы (лирика)
- **StartLyricsOrbs()** — 4 оранжевых эллипса, BlurEffect 120-160px, по краям
- **OrbsTick()** — медленный дрейф (скорость 0.03-0.054, drift 20-35px)
- **StopLyricsOrbs()** — очистка при закрытии панели
- Запускаются автоматически при ShowLyricsPanel, останавливаются при HideLyricsPanel

### Полноэкранный режим
- **_isMaximized** — кастомный флаг (не WindowState.Maximized)
- **OnStateChanged** — перехватывает WindowState.Maximized, ставит Normal + ручной ресайз
- **MaximizeButton_Click** — ручное позиционирование через GetCurrentMonitorWorkArea()
- При максимизации: RootBorder.CornerRadius=0, Window.Background=#0A0A0A, LyricsHeaderScale=1.25
- При восстановлении: RootBorder.CornerRadius=10, Window.Background=Transparent, LyricsHeaderScale=1.0

---

## Важные файлы данных

- **settings.json:** `C:\Users\BricePep\AppData\Local\MusicBox\settings.json`
- **library.json:** `C:\Users\BricePep\AppData\Local\MusicBox\library.json`
- **background.jpg:** `C:\Users\BricePep\AppData\Local\MusicBox\background.jpg`
- **lyrics_cache/:** `C:\Users\BricePep\AppData\Local\MusicBox\lyrics_cache\`

---

## Landing page

- **Путь:** `docs/index.html`
- **Хостинг:** Cloudflare Pages (не в git, удалён через .gitignore)
- **Ссылка скачивания:** `/releases/latest/download/SCNativeSetup.exe` (авто-скачивание)

---

## Что делать пока пользователя нет

1. Если есть очевидные баги из списка выше — фиксить
2. Не делать крупных изменений без пользователя
3. Можно почистить мёртвый код (LyricsWindow, SettingsWindow, DiscordRichPresence пакет)
4. Можно проверить и починить Heart animation

---

## Последние коммиты

```
d4b7f89 Fix orbs, sidebar collapse, hotkey save, unsaved dialog, track context
acc9e69 Refine orbs, fix fullscreen corners, scale lyrics header, smoother animations
7dee3fb Replace karaoke mode with ambient floating orbs on lyrics panel
4e6d161 Fix settings/lyrics layer bug, add palette buttons for custom accent
d0f71ba Fix 9 bugs and add 5 features for SC Native desktop app
```

Удачи!
