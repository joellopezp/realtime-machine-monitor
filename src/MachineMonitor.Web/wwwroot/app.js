"use strict";

const STATUS_LABELS = {
    Running: "En marcha",
    Degraded: "Baja velocidad",
    Stopped: "Detenida",
    Offline: "Sin señal del PLC",
};

const HISTORY_SECONDS = 60;
const cards = new Map();   // machineId -> { element, history: [{t, rpm}] }

const grid = document.getElementById("machines");
const template = document.getElementById("machine-card");
const connectionBox = document.getElementById("connection");
const connectionText = document.getElementById("connection-text");

function setConnection(state, text) {
    connectionBox.dataset.state = state;
    connectionText.textContent = text;
}

function getOrCreateCard(snapshot) {
    let entry = cards.get(snapshot.machineId);
    if (entry) return entry;

    const element = template.content.firstElementChild.cloneNode(true);
    element.querySelector(".name").textContent = snapshot.name;
    element.querySelector(".machine-id").textContent = snapshot.machineId;
    element.querySelector(".nominal").textContent = `Nominal: ${snapshot.nominalRpm} RPM`;
    grid.appendChild(element);

    entry = { element, history: [] };
    cards.set(snapshot.machineId, entry);
    loadHistory(snapshot.machineId, entry);
    return entry;
}

async function loadHistory(machineId, entry) {
    try {
        const response = await fetch(`/api/machines/${encodeURIComponent(machineId)}/history?minutes=1`);
        if (!response.ok) return;
        const readings = await response.json();
        const older = readings.map(r => ({ t: Date.parse(r.timestamp), rpm: r.rpm }));
        entry.history = [...older, ...entry.history].sort((a, b) => a.t - b.t);
    } catch {
        // El histórico es opcional: el gráfico se llena con los datos en vivo.
    }
}

function render(snapshots) {
    const counts = { Running: 0, Degraded: 0, Stopped: 0, Offline: 0 };
    const now = Date.now();

    for (const snapshot of snapshots) {
        counts[snapshot.status]++;
        const entry = getOrCreateCard(snapshot);
        const card = entry.element;

        card.dataset.status = snapshot.status;
        card.querySelector(".status-text").textContent = STATUS_LABELS[snapshot.status];

        const online = snapshot.status !== "Offline" && snapshot.rpm !== null;
        card.querySelector(".rpm-value").textContent = online ? snapshot.rpm : "—";

        const percent = online && snapshot.nominalRpm > 0
            ? Math.min(100, Math.round((snapshot.rpm / snapshot.nominalRpm) * 100))
            : 0;
        card.querySelector(".bar-fill").style.width = `${percent}%`;

        card.querySelector(".last-read").textContent = snapshot.lastReadingAt
            ? `Última lectura: ${new Date(snapshot.lastReadingAt).toLocaleTimeString("es-PE")}`
            : "Sin lecturas";

        if (online) {
            const t = Date.parse(snapshot.lastReadingAt);
            const last = entry.history[entry.history.length - 1];
            if (!last || last.t !== t) entry.history.push({ t, rpm: snapshot.rpm });
        }
        entry.history = entry.history.filter(p => now - p.t <= HISTORY_SECONDS * 1000);
        drawSparkline(card.querySelector(".spark"), entry.history, snapshot.nominalRpm, now, snapshot.status);
    }

    for (const [status, count] of Object.entries(counts)) {
        document.getElementById(`count-${status}`).textContent = count;
    }
}

function drawSparkline(canvas, points, nominal, now, status) {
    const ratio = window.devicePixelRatio || 1;
    const width = canvas.clientWidth;
    const height = canvas.clientHeight;
    if (canvas.width !== width * ratio) {
        canvas.width = width * ratio;
        canvas.height = height * ratio;
    }

    const ctx = canvas.getContext("2d");
    ctx.setTransform(ratio, 0, 0, ratio, 0, 0);
    ctx.clearRect(0, 0, width, height);

    const maxRpm = Math.max(nominal * 1.15, ...points.map(p => p.rpm), 1);
    const x = t => width - ((now - t) / (HISTORY_SECONDS * 1000)) * width;
    const y = rpm => height - (rpm / maxRpm) * (height - 4) - 2;

    // Línea de referencia: velocidad nominal.
    ctx.strokeStyle = "#3a4654";
    ctx.setLineDash([4, 4]);
    ctx.beginPath();
    ctx.moveTo(0, y(nominal));
    ctx.lineTo(width, y(nominal));
    ctx.stroke();
    ctx.setLineDash([]);

    if (points.length < 2) return;

    const colors = { Running: "#2ecc71", Degraded: "#f5c542", Stopped: "#ff5c5c", Offline: "#6b7785" };
    ctx.strokeStyle = colors[status];
    ctx.lineWidth = 2;
    ctx.beginPath();
    points.forEach((p, i) => (i === 0 ? ctx.moveTo(x(p.t), y(p.rpm)) : ctx.lineTo(x(p.t), y(p.rpm))));
    ctx.stroke();
}

const connection = new signalR.HubConnectionBuilder()
    .withUrl("/hubs/machines")
    .withAutomaticReconnect([0, 1000, 2000, 5000, 10000])
    .build();

connection.on("Snapshots", render);
connection.onreconnecting(() => setConnection("connecting", "Reconectando…"));
connection.onreconnected(() => setConnection("connected", "En vivo"));
connection.onclose(() => setConnection("disconnected", "Desconectado"));

async function start() {
    try {
        await connection.start();
        setConnection("connected", "En vivo");
    } catch {
        setConnection("disconnected", "Sin conexión, reintentando…");
        setTimeout(start, 3000);
    }
}

start();
