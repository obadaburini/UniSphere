/* Local image-quality and corner-stability heuristics. No OCR or network calls.
   The camera controller consumes ready; this module never captures a photo. */
window.CardReadiness = (() => {
    'use strict';
    function create() {
        let previous = null, previousCorners = null, steadyFrames = 0;
        return {
            reset() { previous = null; previousCorners = null; steadyFrames = 0; },
            analyze({ data, width, height }, corners) {
                const gray = new Float32Array(width * height);
                let brightness = 0, clipped = 0, motion = 0;
                for (let i = 0; i < gray.length; i++) {
                    const p = i * 4;
                    gray[i] = .299 * data[p] + .587 * data[p + 1] + .114 * data[p + 2];
                    brightness += gray[i];
                    if (gray[i] > 248) clipped++;
                    if (previous?.length === gray.length) motion += Math.abs(gray[i] - previous[i]);
                }
                const hadPrevious = previous?.length === gray.length;
                previous = gray;
                brightness /= gray.length;
                motion /= gray.length;
                let sharpness = 0, samples = 0;
                const fields = [0, 0, 0], fieldCounts = [0, 0, 0];
                for (let y = 1; y < height - 1; y++) for (let x = 1; x < width - 1; x++) {
                    const i = y * width + x;
                    const gradient = Math.abs(gray[i + 1] - gray[i - 1]) + Math.abs(gray[i + width] - gray[i - width]);
                    const nx = x / width, ny = y / height;
                    sharpness += gradient; samples++;
                    // Texture where name, number and major should be. Faculty/barcode are not used.
                    if (nx > .34 && nx < .8 && ny >= .4 && ny < .87) {
                        const row = Math.min(2, Math.floor((ny - .4) / (.47 / 3)));
                        fields[row] += gradient; fieldCounts[row]++;
                    }
                }
                const cornerMotion = corners && previousCorners ? Math.max(...corners.map((p, i) => Math.hypot(p.x - previousCorners[i].x, p.y - previousCorners[i].y))) : Infinity;
                previousCorners = corners;
                const stable = hadPrevious && motion < 12 && cornerMotion < .025;
                steadyFrames = stable ? steadyFrames + 1 : 0;
                let message = 'Card ready';
                if (!corners) message = 'Searching for card';
                else if (brightness < 45 || brightness > 240 || clipped / gray.length > .65) message = 'Improve lighting and avoid glare';
                else if (sharpness / Math.max(1, samples) < 5 || fields.some((sum, i) => sum / Math.max(1, fieldCounts[i]) < 2)) message = 'Image too blurry; adjust focus';
                else if (steadyFrames < 2) message = 'Hold steady';
                return { ready: message === 'Card ready', message };
            }
        };
    }
    return { create };
})();
