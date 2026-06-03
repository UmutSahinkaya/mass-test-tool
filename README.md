# MASS Test Tool

TEDAŞ MASS Head-End onayı için test yazılımı. Ek-2.B'deki 18 senaryoyu adım adım çalıştırır.

## Run

```bash
# Start Mosquitto + app
docker-compose up

# Or run locally
dotnet run --project src/MassTestTool
```

Open http://localhost:5270

## Stack

- .NET 10 Blazor Server (Interactive)
- MQTTnet 4.x
- SignalR (real-time UI)
- xUnit + bUnit + FluentAssertions
