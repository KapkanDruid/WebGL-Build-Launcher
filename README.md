# Unity WebGL Test Server

## English

Small Windows utility for testing Unity WebGL builds locally.

When you start the app:
- it asks you to select a Unity WebGL build folder;
- starts a local HTTP server for that build;
- opens the build in your browser automatically;
- shuts the server down after the build tab or browser window is closed.

### Features

- Supports regular Unity WebGL files.
- Supports `gzip` files like `.gz`.
- Supports `brotli` files like `.br`.
- Supports Unity `.unityweb` files.
- Supports Unity `decompressionFallback`.
- No separate .NET installation required for the released build.

### How To Use

1. Download the latest Windows release.
2. Extract the archive.
3. Run `UnityWebGlTestServer.exe`.
4. Select the root folder of your Unity WebGL build.
5. Make sure the selected folder contains `index.html`.
6. The browser opens automatically.
7. Close the build tab or window when you are done. The local server will stop automatically.

### Build Folder Structure

Select the root WebGL build folder, usually containing:

- `index.html`
- `Build/`
- `TemplateData/`

Do not select only the `Build` folder unless `index.html` is inside it.

### Release Build

Current publish target:
- `Windows x64`
- `self-contained`

Main executable:

`UnityWebGlTestServer.exe`

### Development

Build:

```powershell
dotnet build WebBuildTester.sln
```

Publish:

```powershell
dotnet publish .\UnityWebGlTestServer -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```

## Русский

Небольшая Windows-утилита для локального тестирования Unity WebGL билдов.

После запуска приложение:
- просит выбрать папку с Unity WebGL билдом;
- поднимает локальный HTTP-сервер для этого билда;
- автоматически открывает билд в браузере;
- завершает сервер после закрытия вкладки или окна с билдом.

### Возможности

- Поддержка обычных Unity WebGL файлов.
- Поддержка `gzip` файлов, например `.gz`.
- Поддержка `brotli` файлов, например `.br`.
- Поддержка Unity `.unityweb` файлов.
- Поддержка Unity `decompressionFallback`.
- Для релизной версии не требуется отдельно установленный .NET.

### Как использовать

1. Скачайте последний релиз для Windows.
2. Распакуйте архив.
3. Запустите `UnityWebGlTestServer.exe`.
4. Выберите корневую папку Unity WebGL билда.
5. Убедитесь, что в выбранной папке есть `index.html`.
6. Браузер откроется автоматически.
7. Когда закончите, закройте вкладку или окно с билдом. Локальный сервер завершится автоматически.

### Структура папки билда

Нужно выбирать корневую папку WebGL билда. Обычно в ней лежат:

- `index.html`
- `Build/`
- `TemplateData/`

Не выбирайте только папку `Build`, если внутри нее нет `index.html`.

### Релизная сборка

Текущая публикация:
- `Windows x64`
- `self-contained`

Основной исполняемый файл:

`UnityWebGlTestServer.exe`

### Разработка

Сборка:

```powershell
dotnet build WebBuildTester.sln
```

Публикация:

```powershell
dotnet publish .\UnityWebGlTestServer -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```
