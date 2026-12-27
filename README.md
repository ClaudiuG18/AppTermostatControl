# AppTermostatControl

A mobile application built with C# and .NET MAUI to monitor and control ESP-based thermostats directly on the local network. Android and iOS are implemented and have passed selected bench tests, including deployment to a physical iPhone 17. Production release and broader device validation remain pending.

## Screenshots

### Room Overview
Displays connected rooms, current temperature, humidity, target temperature, heating status, and device connectivity.

![Room overview](screenshots/Screenshot_20261009_172705.jpg)

### Room Details
Provides controls for the target temperature and sensor calibration, along with the current device status.

![Room details](screenshots/Screenshot_20261009_172816.jpg)

## Features

- Monitor temperature and humidity for multiple rooms
- Display device connectivity and visual heating command state (ON, OFF, unknown)
- Adjust the target temperature
- Calibrate temperature sensor readings
- Communicate directly with ESP devices through HTTP/REST
- Manage ESP-based thermostat devices

## Architecture

- **Mobile application:** C#, .NET MAUI, XAML, MVVM
- **Backend:** Node.js and Express
- **Communication:** REST API and JSON
- **Hardware:** ESP-based devices
- **Server environment:** Linux

The mobile application retrieves device data from the ESP local API (`GET /api/data`) and sends control settings directly to the ESP (`POST /api/control`). The separate Node.js backend serves the WebTermostat application.

## Project Goals

This personal project combines mobile application development, backend integration, and embedded systems in a practical IoT solution.

## Technologies

`C#` ` .NET MAUI` `XAML` `MVVM` `Node.js` `Express.js` `REST API` `JSON` `Linux` `ESP32/ESP8266`

## Repositories

- Mobile application: https://github.com/ClaudiuG18/AppTermostatControl
- Backend server: https://github.com/ClaudiuG18/LocalServer
- Web application: https://github.com/ClaudiuG18/WebTermostat
- Firmware: https://github.com/ClaudiuG18/ESP_Cod_Termostat

## Local REST contract verification

Run the contract tests without a MAUI workload using the .NET 10 SDK:

```sh
dotnet run --project tests/LocalApi.Tests/LocalApi.Tests.csproj --configuration Release
```

Local commands update only changed setpoint/calibration fields. Hysteresis is
read-only. A valid ESP acknowledgement and persistent storage confirmation
are separate outcomes. An unconfirmed request is never automatically retried.
A fresh device read checks for changes to edited values before a command is sent;
the local firmware API does not provide an atomic compare-and-set operation,
so simultaneous updates between that read and the POST remain possible.
Use private IPv4 addresses on a trusted LAN.

## iOS build and development deployment

See [IOS.md](IOS.md) for the verified Xcode 27.2 / .NET 10.0.404 setup,
simulator instructions, physical iPhone provisioning and deployment,
troubleshooting, and bench verification results.

## Android build (.NET MAUI 10)

Install a .NET 10 SDK (the repository's `global.json` selects the newest installed 10.0 feature band), then run from the project directory:

```sh
dotnet --version
dotnet workload install maui-android
dotnet build TermostatAndroid.csproj -p:TargetFrameworks=net10.0-android -f net10.0-android -c Debug
```

The Android application requires Android 7.0 (API 24) or newer. The existing Android and iOS application identifiers are unchanged. See [IOS.md](IOS.md) for the iOS build.

### Android Bench (side-by-side testing)

Bench uses the separate application ID `com.companyname.termostatandroid.bench`
and a separate `bin/Bench` / `obj/Bench` build configuration. It includes the
managed assemblies in the APK for direct installation (no Fast Deployment).
It uses the development signing key, not the production key. Keep the same
development key when updating the Bench installation.

```powershell
dotnet build TermostatAndroid.csproj -p:TargetFrameworks=net10.0-android -f net10.0-android -c Bench
$adb = "$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe"
& $adb devices
& $adb install -r ".\bin\Bench\net10.0-android\com.companyname.termostatandroid.bench-Signed.apk"
```

ADB supports wireless debugging on compatible devices. The Bench installation
has its own saved device list; it does not replace the existing application.
Use a dedicated ESP test device. Do not uninstall the existing production
application during testing.

