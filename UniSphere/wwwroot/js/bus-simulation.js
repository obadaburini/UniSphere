// This local playback never requests location, sends coordinates or changes a trip status.
function createBusSimulation(map, text) {
    const el = name => document.getElementById("demo-" + name);
    const panel = document.getElementById("bus-demo");
    const clock = new Intl.DateTimeFormat("en-GB", { timeZone: "Asia/Amman", timeStyle: "medium" });
    let path, distances, total, minutes, departure, marker, frame, started;
    let elapsed = 0, lastSecond = -1;

    function halt() {
        cancelAnimationFrame(frame);
        frame = null;
        el("pause").disabled = true;
        el("start").disabled = false;
    }

    function reset() {
        halt();
        marker?.remove();
        marker = null;
        elapsed = 0;
        lastSecond = -1;
        el("progress").value = 0;
        el("state").textContent = text("جاهزة", "Ready");
        el("update").textContent = "—";
        if (total) metrics(0);
    }

    function metrics(fraction) {
        const arrival = departure + minutes;
        const h = String(Math.floor(arrival / 60) % 24).padStart(2, "0");
        const m = String(arrival % 60).padStart(2, "0");
        el("eta").textContent = h + ":" + m + (arrival >= 1440 ? " (+1)" : "");
        el("left").textContent = ((1 - fraction) * total / 1000).toFixed(1) + text(" كم", " km")
            + " · " + Math.ceil(minutes * (1 - fraction)) + text(" د", " min");
    }

    function configure(line, duration, time) {
        reset();
        panel.hidden = true;
        if (!map || !line || !duration) return;
        path = line;
        minutes = duration;
        const [h, m] = time.split(":").map(Number);
        departure = h * 60 + m;
        distances = [0];
        for (let i = 1; i < path.length; i++)
            distances.push(distances[i - 1] + map.distance(path[i - 1], path[i]));
        total = distances.at(-1);
        if (!(total > 0)) return;
        panel.hidden = false;
        metrics(0);
    }

    function position(meters) {
        // Interpolate by distance, not vertex count. Ignore zero-length segments.
        let lo = 1, hi = distances.length - 1;
        while (lo < hi) {
            const mid = (lo + hi) >> 1;
            if (distances[mid] < meters) lo = mid + 1;
            else hi = mid;
        }
        const from = path[lo - 1], to = path[lo];
        const ratio = (meters - distances[lo - 1]) / (distances[lo] - distances[lo - 1] || 1);
        return from.map((v, i) => v + (to[i] - v) * ratio);
    }

    function tick(now) {
        elapsed = Math.max(0, now - started);
        // One second of playback represents one scheduled minute.
        const fraction = Math.min(1, elapsed / (minutes * 1000));
        marker.setLatLng(position(total * fraction));
        el("progress").value = fraction;
        const second = Math.floor(elapsed / 1000);
        if (second !== lastSecond || fraction === 1) {
            metrics(fraction);
            el("update").textContent = clock.format(new Date());
            lastSecond = second;
        }
        if (fraction < 1) frame = requestAnimationFrame(tick);
        else {
            halt();
            el("state").textContent = text("وصلت المحاكاة", "Demo arrived");
        }
    }

    el("start").onclick = () => {
        if (panel.hidden || frame != null) return;
        if (elapsed >= minutes * 1000) reset();
        if (!marker) {
            marker = L.marker(path[0], {
                icon: L.divIcon({ className: "demo-bus", html: '<i class="bi bi-bus-front-fill"></i>', iconSize: [36,36] }),
                zIndexOffset: 1500, interactive: false, keyboard: false,
                title: text("باص تجريبي", "Simulated bus")
            }).addTo(map);
        }
        started = performance.now() - elapsed;
        el("state").textContent = text("محاكاة جارية", "Simulating");
        el("start").disabled = true;
        el("pause").disabled = false;
        frame = requestAnimationFrame(tick);
    };
    el("pause").onclick = () => {
        halt();
        el("state").textContent = text("متوقفة مؤقتًا", "Paused");
    };
    el("reset").onclick = reset;
    window.addEventListener("pagehide", reset);
    document.addEventListener("visibilitychange", () => {
        if (document.hidden && frame != null) el("pause").click();
    });
    return { configure };
}