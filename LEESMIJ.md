# Ara Sync voor Windows

Met de fysieke knop van de **AKG Ara C22** bedien je de demping in Windows. Het microfoontje in het systeemvak toont de Windows-stand. Rood betekent gedempt, groen betekent niet gedempt en grijs betekent dat er geen verbinding is.

**[Download AraSync.exe](https://github.com/Cyber-Space-nl/AraSync/releases/download/v4.0.0/AraSync.exe)** · [Versie 4.0.0 en controlegetal](https://github.com/Cyber-Space-nl/AraSync/releases/tag/v4.0.0) · [English](README.md)

Voor Windows x64, .NET Framework 4.8 en één aangesloten AKG Ara. Er is geen installatieprogramma of aparte driver nodig.

## Waarom kan Windows waarschuwen?

De uitgegeven versie heeft geen digitale ondertekening. Windows kan de uitgever daardoor niet via een certificaat verifiëren. [Microsoft Defender SmartScreen](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation) kan waarschuwen als een bestand nieuw is en nog weinig reputatie heeft. Op Windows 11 kan [Smart App Control](https://support.microsoft.com/en-gb/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions) een onbekende, ongetekende app blokkeren.

Een reputatiewaarschuwing is op zichzelf geen bewijs van malware. Laat de beveiliging aan. Meldt de virusscanner een specifieke dreiging, of wijkt het controlegetal af? Start het bestand dan niet.

Controleer de download in PowerShell vanuit de downloadmap.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\AraSync.exe
```

De SHA-256 van versie 4.0.0 is `118F8FE5466F06829104BA389ABFAFFAEAC995CD36E0DDE703B802D7D9EA0C4E`. Een overeenkomst bevestigt dat de bestanden gelijk zijn. Dat biedt geen veiligheidsgarantie.

## Gebruik

1. Bewaar de download op een vaste plek en open het programma. Vergelijk het lampje op de AKG met de stand in Windows.
2. Verschillen ze? Kies **Lampje opnieuw instellen of testen**, geef de echte lampstand aan en kies **Knop koppelen zonder test**.
3. Schakel **Ook automatisch de microfoon aanzetten** in als je met de knop ook de demping wilt opheffen. Die keuze geldt voor alle apps die de Windows-ingang gebruiken. Bij een nieuwe installatie staat deze optie uit.
4. Met het kruisje verberg je het venster. Klik op het microfoontje om het te openen. Rechtsklik en kies **Afsluiten** om te stoppen.

Bij **Windows-test starten** druk je bij ieder piepje één keer. De test wijzigt de demping in Windows echt. Je kunt tussendoor hoorbaar zijn. Bij voortijdig stoppen blijft de laatste stand actief.

## Automatisch starten

Maak een snelkoppeling naar het bestand en zet bij **Eigenschappen → Doel** de optie ` --tray` achter het afsluitende aanhalingsteken. Open in de adresbalk van Verkenner `shell:startup` en plaats de snelkoppeling in die map. Verwijder de snelkoppeling om automatisch starten uit te zetten. Om de app te verwijderen sluit je de app af en verwijder je ook het programmabestand.

## Privacy en beperkingen

Ara Sync leest de knopberichten van de AKG. Het programma neemt geen audio op en maakt geen netwerkverbinding. De voorkeur voor automatisch aanzetten staat in `HKCU\Software\AraSync` onder `AutoOpen`.

De knopberichten geven geen betrouwbare absolute lampstand. De app neemt bij opstarten of opnieuw verbinden de bestaande Windows-stand over. Een gemiste druk of een wijziging in een andere app kan tot een verschil leiden. Controleer bij twijfel het lampje én de Windows-stand.

## Zelf bouwen

Draai `.\Build.ps1` en `.\Test.ps1` in PowerShell vanuit de projectmap. De tests gebruiken een gesimuleerde microfoon. De compiler genereert per build een nieuw tijdstempel en een nieuwe module-ID. Daardoor kan een eigen build een andere hash hebben.

[MIT-licentie](LICENSE) © 2026 Cyber-Space-nl. Onafhankelijk project zonder banden met AKG of Harman.
