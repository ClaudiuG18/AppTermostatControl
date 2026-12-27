# AppTermostatControl pentru iPhone și iPad

Proiectul MAUI folosește aceleași pagini ca Android. Pentru iOS folosește SDK .NET 10, workload-ul maui-ios și versiunea Xcode compatibilă cu acel workload. Fișierul `global.json` selectează SDK-ul .NET 10 instalat. Verifică SDK-ul activ cu `dotnet --version` (10.0.x). Pe Windows poți lucra cu Visual Studio și un Mac conectat prin Pair to Mac.

## Simulator pe Mac cu Apple Silicon

Din rădăcina proiectului rulează

```sh
dotnet workload install maui-ios
dotnet build TermostatAndroid.csproj -p:TargetFrameworks=net10.0-ios -f net10.0-ios -c Debug -r iossimulator-arm64 -t:Run
```

Pe Mac Intel înlocuiește `iossimulator-arm64` cu `iossimulator-x64`. Parametrul TargetFrameworks limitează inclusiv restaurarea pachetelor la iOS.

## iPhone real

1. Configurează în Xcode echipa Apple și semnarea pentru identificatorul propus `de.claudiu-ghise.termostat`. Dacă este indisponibil, modifică ApplicationId numai în grupul iOS din proiect și folosește același identificator în profilul de dezvoltare.
2. Asociază telefonul cu Mac-ul, activează Developer Mode dacă este necesar și selectează telefonul în IDE. Folosește profilul de dezvoltare care include dispozitivul. Rulează configurația Debug.
3. Conectează telefonul la aceeași rețea locală cu ESP-urile. În Setări → Adaugă ESP introdu numele și IPv4 privat, fără protocol sau port. Lista este salvată pe dispozitiv. La prima citire permite accesul la rețeaua locală.
4. Verifică temperatura, umiditatea și releul. Dacă nu apare camera, verifică permisiunea Rețea locală în configurările iOS și deschide în Safari `http://IP-UL-ESP/api/data` cu IP-ul real. După acordarea permisiunii, aplicația reîncearcă automat.
5. Redenumește camera și revino pe ecranul principal. Verifică numele după repornire. Pe un ESP de test verifică salvarea și recitirea temperaturii dorite și calibrării. Histerezisul este doar pentru citire. Restabilește valorile inițiale. Verifică și revenirea rapidă din Setări, ștergerea unei camere de test și modurile luminos și întunecat.

## Comunicare

Serviciul apelează direct adresa configurată pentru fiecare cameră prin GET /api/data și POST /api/control. Un server intermediar trebuie să implementeze aceleași rute. Comenzile HTTP sunt necriptate. Folosește doar o rețea de încredere. Excepțiile ATS sunt definite pentru 10.0.0.0/8, 172.16.0.0/12 și 192.168.0.0/16. Simulatorul nu validează dialogul de permisiune de pe telefon.
