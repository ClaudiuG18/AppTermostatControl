# AppTermostatControl

A mobile application built with C# and .NET MAUI to monitor and control ESP-based thermostats directly on the local network. Android is implemented; iOS support is under development.

## Screenshots

### Room Overview
Displays connected rooms, current temperature, humidity, target temperature, heating status, and device connectivity.

![Room overview](screenshots/Screenshot_20261009_172705.jpg)

### Room Details
Provides controls for the target temperature and sensor calibration, along with the current device status.

![Room details](screenshots/Screenshot_20261009_172816.jpg)

## Features

- Monitor temperature and humidity for multiple rooms
- Display device connectivity and heating status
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

