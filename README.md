# DSC Setup

Een nieuwe Windows-pc in één keer klaar: **vink je apps aan** en **schoon Windows op**, zodat het alleen draait wat je nodig hebt. In de DSC-huisstijl, gebouwd met C# en WPF.

![Apps kiezen](docs/apps.png)

## Wat kan het

### Apps installeren
Vink aan wat je wilt en klik op **Installeren**. DSC Setup ziet zelf welke apps je al hebt.

| Onderdeel | Apps |
|---|---|
| **Gaming** | Steam · Epic Games · EA app · Battle.net · VALORANT + Riot Client · League of Legends + Riot Client · Minecraft Launcher · CurseForge · Jagex Launcher |
| **Randapparatuur** | SteelSeries GG · Logitech G HUB · Corsair iCUE |
| **Communicatie** | Discord · Outlook |
| **Ontwikkelen** | Visual Studio Code · GitHub Desktop · Docker Desktop |
| **Hulpmiddelen** | Claude · EarTrumpet |

- Apps komen via **winget** (de officiële pakketbeheerder van Windows) of de **Microsoft Store**, altijd met het exacte pakket-id.
- De **Riot Client** bestaat niet los in winget; hij komt mee met VALORANT of League of Legends (Europese servers).
- De **Jagex Launcher** staat niet in winget. Die wordt van de officiële Jagex-server gedownload, en DSC Setup start hem **alleen als de digitale handtekening geldig is en van Jagex is**.

### Windows opschonen

![Windows opschonen](docs/opschonen.png)

| Onderdeel | Aanpassingen |
|---|---|
| **Privacy** | telemetrie beperken, advertentie-ID uit, activiteitengeschiedenis uit, geen "ervaringen op maat" |
| **Start & zoeken** | reclame en suggesties uit (ook geen stilletjes geïnstalleerde spelletjes), Bing uit Start-zoeken, widgets uit, Copilot uit |
| **Verkenner** | bestandsextensies tonen, verborgen bestanden tonen, klassiek rechtermuismenu |
| **Gaming & prestaties** | Game DVR uit, muisversnelling uit, energieplan "hoge prestaties" |
| **Voorgeïnstalleerde apps** | o.a. Nieuws, Solitaire, Tips, Feedback-hub, Clipchamp, Cortana, Power Automate |

Elke aanpassing is **Aanbevolen**, **Optioneel** of **Let op**. Met "Aanbevolen selecteren" kies je de veilige basis in één klik.

## Veilig by design
- **Wordt nooit aangeraakt:** Windows Defender, UAC, Windows Update, SmartScreen en de firewall.
- **Wordt nooit verwijderd:** de Microsoft Store, App Installer (winget) en de Xbox-onderdelen die Minecraft en Game Pass nodig hebben. Unit-tests bewaken beide lijsten.
- **Herstelpunt:** vóór het toepassen maakt DSC Setup een Windows-herstelpunt.
- **Precies terugdraaien:** de oorspronkelijke waarden worden bewaard in `%LocalAppData%\DSCSetup\backup.json`. "Terugdraaien" zet dus terug wat er écht stond, niet wat we denken dat de standaard is. Alleen verwijderde apps kunnen niet automatisch terug; die installeer je opnieuw via de Store.
- **Proefmodus:** zet "Proefmodus (niets wijzigen)" aan en het logboek laat precies zien wat er zou gebeuren. Er wordt dan niets geïnstalleerd of aangepast.

![Logboek van een proefrun](docs/logboek.png)

## Gebruiken
DSC Setup start zonder beheerdersrechten. Rondkijken, apps installeren en de proefmodus werken direct. Om Windows aan te passen klik je op **Herstart als beheerder**.

Vereist Windows 10 (2004+) of 11 en de [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) (of nieuwer).

## Ontwikkelen
```powershell
dotnet build
dotnet test                                   # 33 tests, zonder je echte register aan te raken
dotnet run --project src/DSCSetup -- --proef  # start in proefmodus
```

Eén los .exe-bestand maken:
```powershell
dotnet publish src/DSCSetup -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

### Opbouw
| Project | Inhoud |
|---|---|
| `src/DSCSetup.Core` | Alle logica zonder UI: app- en tweakcatalogus, winget, de tweak-engine met back-ups, en `ISystemAccess` (de enige weg naar het register en naar processen) |
| `src/DSCSetup` | De WPF-app |
| `tests/DSCSetup.Tests` | xUnit-tests met een nep-systeem in het geheugen |

Omdat alle wijzigingen via `ISystemAccess` lopen, krijg je de proefmodus (`DryRunSystem`) en testbaarheid (`FakeSystem`) vanzelf. Een tweak kan niets wijzigen buiten het logboek om.

De schermafbeeldingen hierboven maakt de app zelf: `DSCSetup.exe --render docs --lang en` tekent elke pagina naar een PNG, in proefmodus.

**Taal:** de app is standaard Engels; met de knop EN/NL rechts in de tabbalk schakel je naar Nederlands (de keuze wordt bewaard in `HKCUSoftwareDSCSetup`). Alle teksten staan in het Engels in de code, de Nederlandse vertalingen in `src/DSCSetup.Core/Lang.cs`.

---

© 2026 DStrangerCreations. Lettertype: [Inter](https://rsms.me/inter/) (SIL Open Font License).
