(() => {
    "use strict";
    const stage = document.querySelector(".point-selector-stage");
    if (!stage) return;
    const image = stage.querySelector("img");
    const marker = stage.querySelector(".point-selector-marker");
    const x = document.getElementById("X"), y = document.getElementById("Y");
    const status = document.getElementById("point-selector-status");
    function draw() {
        const left = Number(x.value), top = Number(y.value);
        marker.hidden = !x.value || !y.value || !Number.isFinite(left) || !Number.isFinite(top) || left < 0 || left > 1 || top < 0 || top > 1;
        if (!marker.hidden) { marker.style.left = (left * 100) + "%"; marker.style.top = (top * 100) + "%"; }
    }
    function set(left, top) {
        x.value = Math.min(1, Math.max(0, left)).toFixed(4); y.value = Math.min(1, Math.max(0, top)).toFixed(4);
        x.dispatchEvent(new Event("change", { bubbles: true })); y.dispatchEvent(new Event("change", { bubbles: true }));
        draw(); status.textContent = "Point selected at " + (Number(x.value) * 100).toFixed(1) + "% from the left and " + (Number(y.value) * 100).toFixed(1) + "% from the top.";
    }
    stage.addEventListener("click", event => {
        if (!image.naturalWidth) return;
        const rect = image.getBoundingClientRect();
        if (rect.width && rect.height) set((event.clientX - rect.left) / rect.width, (event.clientY - rect.top) / rect.height);
    });
    stage.addEventListener("keydown", event => {
        if (!image.naturalWidth) return;
        const left = x.value ? Number(x.value) : 0.5, top = y.value ? Number(y.value) : 0.5;
        const offsets = { ArrowLeft: [-0.01, 0], ArrowRight: [0.01, 0], ArrowUp: [0, -0.01], ArrowDown: [0, 0.01], Enter: [0, 0], " ": [0, 0] };
        if (offsets[event.key]) { event.preventDefault(); set(left + offsets[event.key][0], top + offsets[event.key][1]); }
    });
    image.addEventListener("error", () => { status.textContent = "The image could not load. Replace the floor plan or enter coordinates below."; });
    x.addEventListener("input", draw); y.addEventListener("input", draw); draw();
})();
