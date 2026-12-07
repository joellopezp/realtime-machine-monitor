# 🏭 Realtime Machine Monitor

[![CI](https://github.com/joellopezp/realtime-machine-monitor/actions/workflows/ci.yml/badge.svg)](https://github.com/joellopezp/realtime-machine-monitor/actions/workflows/ci.yml)
![.NET 8](https://img.shields.io/badge/.NET-8-512BD4)
![SignalR](https://img.shields.io/badge/SignalR-WebSockets-0078D4)
![License: MIT](https://img.shields.io/badge/license-MIT-green)

Monitoreo de máquinas industriales **en tiempo real**. Un worker en .NET lee la velocidad (RPM) de cada máquina desde un **PLC Siemens**, guarda el histórico y publica el estado de la planta por **SignalR (WebSockets)** a un dashboard con **semáforo**: verde en marcha, amarillo con baja velocidad, rojo detenida y gris sin señal.

![Dashboard](docs/dashboard.png)

> **Contexto.** Construí una solución así en producción para monitorear máquinas de impresión industrial en una planta de plásticos, como parte de un ERP a medida. Ese código es privado. Este repositorio es una reimplementación desde cero, con datos simulados, de la misma arquitectura.

---

## ¿Qué resuelve?

En planta, saber si una máquina está parada o trabajando lenta suele depender de que alguien pase a mirarla. Este sistema lo hace visible al instante para supervisión y producción:

- **Semáforo por máquina**, calculado contra su velocidad nominal.
- **Detección de falla de comunicación**: si el PLC deja de responder, la máquina pasa a gris en lugar de mostrar un dato viejo como si fuera actual.
- **Histórico** de lecturas en base de datos para análisis de paradas y eficiencia.
- **Tendencia del último minuto** en cada tarjeta.

## Arquitectura

```mermaid
flowchart LR
    PLC["PLC Siemens S7<br/>(o simulador)"] -- "S7 / ISO-on-TCP<br/>DB1.DBW0 …" --> W

    subgraph APP["ASP.NET Core 8"]
        W["PlcPollingWorker<br/>BackgroundService"] --> T["MachineStateTracker<br/>+ StatusClassifier"]
        W --> DB[("SQLite<br/>histórico")]
        W --> H["MachineHub<br/>SignalR"]
        API["API REST<br/>/api/machines"] --> T
        API --> DB
    end

    H -- "WebSockets<br/>1 mensaje/s" --> UI["Dashboard<br/>semáforo + tendencia"]
    UI -- "histórico inicial" --> API
```

| Proyecto | Responsabilidad |
|---|---|
| `MachineMonitor.Core` | Dominio sin dependencias externas: modelos, reglas del semáforo, estado de la planta y PLC simulado. |
| `MachineMonitor.Plc.S7` | Lectura de PLCs Siemens S7-300/400/1200/1500 con [S7netplus](https://github.com/S7NetPlus/s7netplus). |
| `MachineMonitor.Storage.Sqlite` | Persistencia del histórico de lecturas. |
| `MachineMonitor.Web` | Worker de lectura, hub de SignalR, API REST y dashboard. |
| `MachineMonitor.Core.Tests` | Pruebas unitarias con xUnit. |

### Decisiones de diseño

- **El dominio no depende de la infraestructura.** `IPlcReader` e `IReadingStore` permiten cambiar el PLC real por el simulado, o SQLite por otra base de datos, sin tocar las reglas del semáforo.
- **Las reglas del semáforo son una función pura** (`StatusClassifier`), así que se prueban sin PLC, sin base de datos y sin depender del reloj.
- **Una máquina que falla no detiene a las demás.** Cada lectura se aísla, y una caída de la base de datos tampoco corta el tablero en vivo.
- **Una conexión S7 compartida y serializada**, porque el protocolo no admite pedidos concurrentes sobre el mismo socket. Si se cae, se reconecta sola en el siguiente ciclo.
- **Push, no polling desde el navegador**: el servidor lee el PLC una sola vez por ciclo y lo reparte por SignalR a todos los clientes conectados, sin importar cuántos haya.

## Cómo ejecutarlo

### Con Docker

```bash
docker compose up --build
```

Abre http://localhost:8080. El modo por defecto es **simulado**: seis máquinas que alternan entre marcha normal, baja velocidad, paradas y pérdidas de comunicación.

### Con el SDK de .NET 8

```bash
dotnet test
dotnet run --project src/MachineMonitor.Web
```

### Con un PLC Siemens real

En `appsettings.json` (o con variables de entorno) cambia el modo a `S7`, indica la IP de la CPU y la dirección donde cada máquina publica sus RPM:

```json
"Monitor": {
  "PlcMode": "S7",
  "S7": { "CpuType": "S71200", "Ip": "192.168.0.10", "Rack": 0, "Slot": 1 },
  "Machines": [
    { "Id": "IMP-01", "Name": "Impresora 1", "NominalRpm": 180, "PlcAddress": "DB1.DBW0" }
  ]
}
```

> En S7-1200/1500 el bloque de datos debe tener desactivado el *acceso optimizado* y la CPU debe permitir *PUT/GET*, para que pueda leerse por dirección absoluta.

## Configuración del semáforo

| Parámetro | Por defecto | Significado |
|---|---|---|
| `DegradedBelowRatio` | `0.8` | Por debajo del 80 % de la velocidad nominal, la máquina pasa a amarillo. |
| `StoppedAtOrBelowRpm` | `5` | Con 5 RPM o menos se considera detenida. |
| `OfflineAfter` | `00:00:05` | Sin lecturas válidas durante 5 segundos, la máquina pasa a gris. |
| `PollingIntervalMs` | `1000` | Frecuencia de lectura del PLC. |

## API

| Método | Ruta | Descripción |
|---|---|---|
| `GET` | `/api/machines` | Estado actual de todas las máquinas. |
| `GET` | `/api/machines/{id}/history?minutes=10` | Histórico de RPM de una máquina. |
| `GET` | `/health` | Verificación de salud. |
| WS | `/hubs/machines` | Hub de SignalR; emite `Snapshots` en cada ciclo. |

## Stack

C# · .NET 8 · ASP.NET Core · SignalR · BackgroundService · S7netplus · SQLite · JavaScript · xUnit · Docker · GitHub Actions

## Próximos pasos

- Calcular el OEE (disponibilidad × rendimiento × calidad) por turno a partir del histórico.
- Registrar motivos de parada desde el dashboard.
- Alertas por Teams o correo cuando una máquina lleva más de N minutos detenida.
- Soporte para OPC UA, además de S7.

---

Hecho por **Joel López** · [LinkedIn](https://www.linkedin.com/in/joel-lopezp/)
