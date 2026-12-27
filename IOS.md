# AppTermostatControl pentru iPhone și iPad

Aplicația .NET MAUI folosește aceleași pagini și același contract REST local
ca versiunea Android. Acest ghid descrie instalarea de dezvoltare, nu
distribuția prin App Store.

## 1. Mediu de dezvoltare verificat

| Componentă | Configurație verificată la 27.12.2026 |
| --- | --- |
| Mac | MacBook Apple Silicon (M4 Pro) |
| .NET SDK | 10.0.404 |
| Xcode | 27.2 (27B52) |
| Simulator | iPhone 18 Pro, iOS 27.2 |
| Dispozitiv fizic | iPhone 17 |
| Target framework | net10.0-ios |
| Bundle identifier | de.claudiu-ghise.termostat |

Verifică mediul înainte de build:

```sh
dotnet --version
dotnet workload list
xcode-select -p
xcodebuild -version
xcrun simctl list runtimes
```

Fișierul `global.json` selectează cel mai recent SDK .NET 10 instalat
prin `latestFeature`. Instalează workload-ul `maui-ios` dacă lipsește,
folosind un SDK și un workload compatibile cu versiunea Xcode.
Nu actualiza workload-urile sau Xcode independent fără să verifici
compatibilitatea în [documentația Microsoft](https://aka.ms/xcode-requirement).

UIKit Scene Lifecycle este configurat în `Platforms/iOS/Info.plist` și
`SceneDelegate.cs`. Nu dezactiva validarea `ValidateSceneManifest` pentru
a ocoli eroarea MT7199. MacCatalyst are o configurare similară, dar nu a fost
validat funcțional.

## 2. Simulator (Apple Silicon)

Instalează runtime-ul iOS din Xcode → Settings → Components, dacă lipsește:

```sh
xcodebuild -downloadPlatform iOS
xcrun simctl list devices available
```

Selectează UUID-ul unui dispozitiv pentru runtime-ul instalat (nu un UUID
dintr-o versiune iOS veche). Setează variabila cu UUID-ul real:

```sh
SIM_UDID="REPLACE_WITH_SIMULATOR_UUID"
dotnet build TermostatAndroid.csproj -p:TargetFrameworks=net10.0-ios -f net10.0-ios -c Debug -r iossimulator-arm64
xcrun simctl boot "$SIM_UDID"
open /Applications/Xcode.app/Contents/Applications/DeviceHub.app
xcrun simctl bootstatus "$SIM_UDID" -b
xcrun simctl install "$SIM_UDID" bin/Debug/net10.0-ios/iossimulator-arm64/TermostatAndroid.app
xcrun simctl launch "$SIM_UDID" de.claudiu-ghise.termostat
```

Dacă simulatorul este deja pornit, sari peste comanda `boot`.
În Xcode 27, Device Hub înlocuiește Simulator.app. Pentru alte locații
Xcode adaptează calea. Pe Mac Intel, runtime identifier este
`iossimulator-x64`, dacă toolchain-ul respectiv îl suportă.

## 3. iPhone fizic: provisioning inițial

1. Conectează iPhone-ul la Mac, confirmă Trust This Computer și deschide
   Device Hub. Activează Developer Mode din Settings → Privacy & Security
   pe iPhone, apoi confirmă după restart.
2. În Xcode → Settings → Accounts, autentifică-te cu contul Apple
   autorizat să semneze aplicația.
3. Verifică dispozitivele și identitățile de semnare:

```sh
xcrun devicectl list devices
security find-identity -v -p codesigning
```

Dacă profilul existent este compatibil cu bundle ID-ul, certificatul și
iPhone-ul, îl poți utiliza direct. Dacă nu este disponibil sau este vechi:

1. Creează un proiect temporar iOS App (SwiftUI) în Xcode **în afara
   repository-ului MAUI**. Product Name: Termostat; Organization Identifier:
   de.claudiu-ghise.
2. În target → Signing & Capabilities, activează Automatically manage
   signing, selectează echipa Apple și verifică Bundle Identifier:
   `de.claudiu-ghise.termostat`.
3. Selectează iPhone-ul fizic și apasă Run. Dacă Xcode solicită acordul
   actualizat (PLA), consultă [contul Apple Developer](https://developer.apple.com/account/).
   Dacă codesign solicită acces la cheie, introdu parola keychain-ului
   login local, nu parola Apple ID.
4. După instalarea reușită a proiectului temporar, localizează profilul:

```sh
find ~/Library/Developer/Xcode/DerivedData -path "*/Debug-iphoneos/Termostat.app/embedded.mobileprovision"
```

Alege calea din build-ul reușit, înlocuiește placeholder-ele de mai jos și
inspectează numai câmpurile necesare:

```sh
PROFILE_PATH="REPLACE_WITH_EMBEDDED_PROFILE_PATH"
DEVICE_UDID="REPLACE_WITH_PHYSICAL_IPHONE_UDID"
PROFILE_PLIST=$(mktemp)
security cms -D -i "$PROFILE_PATH" > "$PROFILE_PLIST"
/usr/libexec/PlistBuddy -c "Print :Name" "$PROFILE_PLIST"
/usr/libexec/PlistBuddy -c "Print :ExpirationDate" "$PROFILE_PLIST"
/usr/libexec/PlistBuddy -c "Print :Entitlements:application-identifier" "$PROFILE_PLIST"
/usr/libexec/PlistBuddy -c "Print :ProvisionedDevices" "$PROFILE_PLIST"
PROFILE_UUID=$(/usr/libexec/PlistBuddy -c "Print :UUID" "$PROFILE_PLIST")
rm "$PROFILE_PLIST"
```

Continuă doar dacă profilul este valabil, include UDID-ul iPhone-ului și
autorizează bundle identifier-ul aplicației (explicit sau wildcard).
Profilul trebuie să includă și certificatul de dezvoltare folosit.
Variabilele trebuie păstrate în aceeași sesiune de terminal.
Nu introduce UDID-uri, UUID-uri de profil, parole, chei private sau fișiere
de provisioning în Git.

## 4. Build și instalare pe iPhone

Din rădăcina repository-ului MAUI, folosind variabilele de mai sus:

```sh
dotnet build TermostatAndroid.csproj -p:TargetFrameworks=net10.0-ios -f net10.0-ios -c Debug -r ios-arm64 -p:CodesignProvision="$PROFILE_UUID"
xcrun devicectl device install app --device "$DEVICE_UDID" bin/Debug/net10.0-ios/ios-arm64/TermostatAndroid.app
xcrun devicectl device process launch --device "$DEVICE_UDID" de.claudiu-ghise.termostat
```

Dacă există mai multe certificate, se poate selecta identitatea compatibilă
prin `-p:CodesignKey="IDENTITATEA_DE_SEMNARE"` sau configurația IDE.
Nu include valori personale în csproj. Aplicația temporară are același
bundle ID: instalarea MAUI o înlocuiește dacă semnarea este compatibilă.
Nu folosi această procedură peste o aplicație existentă cu date importante
fără backup și verificarea identității.

Pentru actualizări repetă build + install cu profilul încă valabil.
Dacă s-a schimbat dispozitivul, certificatul sau profilul a expirat,
regenerează și verifică profilul înainte de build.

## 5. Verificare funcțională

Conectează telefonul la aceeași rețea locală cu ESP-ul de test. Introdu
numele și IPv4 privat (fără protocol sau port) în lista de dispozitive.
Acordă accesul la rețeaua locală dacă iOS îl solicită.

- Verifică temperatura, umiditatea, setpoint-ul și comanda releului.
- Modifică setpoint-ul și calibrarea pe un ESP de test, verifică
  răspunsul și restabilește valorile inițiale. Histerezisul este read-only.
- Deconectează ESP-ul: camera trebuie să rămână în listă și să treacă
  automat Offline fără navigare între pagini.
- Reconectează ESP-ul: starea Online și datele trebuie să revină automat.
- Închide și redeschide aplicația: dispozitivul trebuie să rămână salvat.
- Verifică funcționarea independentă de cablul USB.
- Pentru regresie completă, verifică și redenumirea, ștergerea unei
  camere de test, navigarea și modurile luminos/întunecat.

Citire independentă de UI (înlocuiește IP-ul):

```sh
curl -sS "http://ESP_PRIVATE_IPV4/api/data" | python3 -m json.tool
```

### Rezultat verificare 27.12.2026

Referință cod: `ae807f5` (UIKit Scene Lifecycle, integrat în develop).

| Test | Rezultat |
| --- | --- |
| Build simulator Apple Silicon | PASS — log de compilare |
| Lansare pe simulator iOS 27.2 | PASS — confirmare tester |
| Comunicare locală, setpoint, calibrare, Offline și revenire în simulator | PASS — confirmare tester |
| Build ios-arm64 | PASS — log de compilare |
| Generare profil, instalare și verificare funcțională pe iPhone 17 | PASS — confirmare tester |
| Local API Contract (GitHub Actions) | PASS |
| iPad fizic, MacCatalyst, distribuție App Store | NOT TESTED |

Rezultatele funcționale sunt confirmări raportate de tester, nu dovezi
automatizate pentru fiecare pas individual. Versiunea exactă de iOS a
telefonului fizic nu a fost înregistrată. Nu reprezintă certificare pentru
producție, verificare electrică a instalației de încălzire sau validare
exhaustivă a tuturor dispozitivelor iOS.

### Regresie interfață, după commit `b337148`

Cardurile cu colțuri rotunjite și indicatorul vizual de încălzire (ON, OFF,
necunoscută) au fost confirmate de tester pe iPhone și Android Bench.
Verificarea a inclus menținerea cardurilor la întreruperea comunicației și
actualizarea automată după reconectare. GitHub Actions Local API Contract:
PASS. Indicatorul reflectă comanda raportată de ESP, nu confirmarea fizică
a releului. Confirmările vizuale sunt raportate de tester.

## 6. Depanare

| Simptom | Acțiune |
| --- | --- |
| .NET pentru iOS necesită alt Xcode | Verifică SDK-ul și workload-ul compatibile; evită actualizarea necontrolată. |
| MT7199 | Verifică UIApplicationSceneManifest și MauiUISceneDelegate. |
| Unable to determine runtime bundle | Instalează runtime-ul iOS și selectează UUID-ul nou. |
| Simulator.app does not exist în Xcode 27 | Deschide DeviceHub.app. |
| 0xe8008012 / integrity could not be verified | Decodează embedded.mobileprovision; verifică UDID, data expirării, App ID și certificatul. Regenerează profilul dacă nu este compatibil. |
| PLA Update available | Verifică acordurile contului Apple Developer, apoi Try Again în Xcode. |
| codesign cere parola keychain | Folosește parola keychain-ului login; nu reseta keychain-ul sau revoca certificate fără o strategie de recuperare. |
| ESP indisponibil | Verifică Wi-Fi, permisiunea Local Network, IP-ul și API-ul local. |

## 7. Comunicare și limitări

Serviciul apelează direct ESP-ul prin GET /api/data și POST /api/control.
Backend-ul LocalServer deservește separat aplicația WebTermostat.
Comenzile HTTP locale sunt necriptate: folosește doar o rețea de
încredere. Excepțiile ATS sunt definite pentru 10.0.0.0/8, 172.16.0.0/12 și
192.168.0.0/16. Simulatorul nu validează dialogul de permisiune de pe telefon.

Referințe:
- [Apple: Device Hub](https://developer.apple.com/documentation/xcode/managing-your-simulated-and-physical-devices-in-device-hub/)
- [Apple: provisioning profiles](https://developer.apple.com/documentation/technotes/tn3125-inside-code-signing-provisioning-profiles)
- [Apple: set up code signing](https://developer.apple.com/documentation/xcode/running-your-app-on-simulated-or-physical-devices)
- [Microsoft: manual provisioning](https://learn.microsoft.com/dotnet/maui/ios/device-provisioning/manual-provisioning?view=net-maui-10.0)
