# --- Compilación ---
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Primero solo los .csproj, para aprovechar la caché de Docker en el restore.
COPY global.json Directory.Build.props ./
COPY src/MachineMonitor.Core/MachineMonitor.Core.csproj src/MachineMonitor.Core/
COPY src/MachineMonitor.Storage.Sqlite/MachineMonitor.Storage.Sqlite.csproj src/MachineMonitor.Storage.Sqlite/
COPY src/MachineMonitor.Plc.S7/MachineMonitor.Plc.S7.csproj src/MachineMonitor.Plc.S7/
COPY src/MachineMonitor.Web/MachineMonitor.Web.csproj src/MachineMonitor.Web/
RUN dotnet restore src/MachineMonitor.Web/MachineMonitor.Web.csproj

COPY src/ src/
RUN dotnet publish src/MachineMonitor.Web/MachineMonitor.Web.csproj -c Release -o /app --no-restore

# --- Ejecución ---
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8080 \
    ConnectionStrings__Readings="Data Source=/app/data/readings.db"

RUN mkdir -p /app/data && chown -R app:app /app/data
USER app

EXPOSE 8080
ENTRYPOINT ["dotnet", "MachineMonitor.Web.dll"]
