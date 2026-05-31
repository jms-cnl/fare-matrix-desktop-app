# Fare Matrix Desktop App

A Windows desktop application for comparing commuter fares between selected locations.

## Features

- Compares traditional jeepney, modern jeepney, and bus fares
- Displays route markers on a map
- Uses built-in fallback locations when the local database is unavailable
- Includes fallback distance calculation so the public portfolio version runs without a private routing API key

## Run the Project

1. Open `CommuterFareTrackerSystem.slnx` in Visual Studio.
2. Restore NuGet packages.
3. Build and run the project.

The application targets .NET Framework 4.7.2.

## Optional Environment Variables

The original project supported OpenRouteService integration for road-distance routing. This public portfolio version does not include a private API key and runs using its built-in fallback calculation.

These settings remain optional:

- `OPENROUTESERVICE_API_KEY`: enables road-distance routing.
- `COMMUTER_FARE_DB_CONNECTION`: overrides the local MySQL connection string.

Do not commit private API keys or database passwords.
