# scrcpy-ime-sync

> Unfortunately, this page is not available in English yet. You can translate it yourself, for example with your browser's built-in translator.

Автоматическая синхронизация раскладки клавиатуры между Windows и Android (Gboard) при работе через `scrcpy --keyboard=uhid`.

## Зачем это нужно

- В стандартном режиме `scrcpy` (`--keyboard=sdk`) нельзя вводить кириллицу (`WARN: Could not inject char u+0442`).
- В режиме `--keyboard=uhid` (эмуляция физической HID-клавиатуры) кириллица работает, но раскладкой управляет сам Android, игнорируя раскладку Windows. На Android 17 (Pixel) `Ctrl + Пробел` не переключает язык Gboard, а `Win + Пробел` перехватывается Windows.

`scrcpy-ime-sync` решает обе проблемы: когда окно `scrcpy` в фокусе, он каждые 50 мс проверяет текущую раскладку Windows (`GetKeyboardLayout`) и через постоянный процесс `adb shell` переключает активный subtype Gboard (`selected_input_method_subtype`) на соответствующий язык. Переключение в Windows по **`Alt + Shift`** или **`Win + Пробел`** сразу меняет язык и на телефоне.

## Как работает

1. При запуске берёт одиночный `Local\scrcpy-ime-sync` мьютекс и ждёт появления процесса `scrcpy.exe`.
2. Держит постоянный `adb shell` со сбросом ввода (`settings put secure selected_input_method_subtype <id>`), чтобы переключение происходило за несколько миллисекунд без запуска нового `adb.exe` на каждое нажатие.
3. Когда активное окно принадлежит `scrcpy.exe`, сопоставляет язык потока (`0x19` → русский `-1807566855`, иначе английский `-1097284911`) и при изменении отправляет команду в `adb shell`.
4. Автоматически завершается сразу после закрытия `scrcpy.exe`.

> При необходимости под свой набор раскладок Gboard идентификаторы subtype можно посмотреть командой:
> `adb shell settings get secure enabled_input_methods`

## Сборка

Требуется только стандартный `.NET Framework 4.x` из состава Windows (никаких внешних SDK/зависимостей):

```powershell
.\build.ps1
```

Либо сразу собрать в папку со `scrcpy`:

```powershell
.\build.ps1 -OutDir "$env:LOCALAPPDATA\Programs\scrcpy\scrcpy-win64-v5.0.1"
```

## Запуск вместе со scrcpy

```bat
start "" scrcpy-ime-sync.exe && start "" scrcpy.exe --keyboard=uhid
```
