# KGV Chance Checker

A native Windows app that estimates whether King George V School may suspend
classes tomorrow due to severe weather.

The app combines live official data from:

- Hong Kong Observatory 9-day forecast
- Hong Kong Observatory local forecast
- Current weather warning summary
- HKO special weather tips

It interprets those signals using Education Bureau and ESF inclement-weather
rules. The percentage is an unofficial, transparent heuristic. It is not a
school closure announcement.

## Run

Open:

`dist\KGV Chance Checker.exe`

The app needs an internet connection to refresh its live information.

## Rebuild

Right-click `build.ps1`, choose **Run with PowerShell**, or run:

```powershell
.\build.ps1
```
