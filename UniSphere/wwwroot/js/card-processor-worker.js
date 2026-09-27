/* OpenCV runs off the UI thread. Only pixels supplied by this page are processed. */
importScripts('../lib/opencv/opencv.js');
// This official build exposes an Emscripten self-returning thenable, not a Promise.
const ready = new Promise(resolve => { if (cv.Mat) resolve(); else cv.then(() => resolve()); });
const distance = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);
function order(points) {
    const center = points.reduce((c, p) => ({ x: c.x + p.x / 4, y: c.y + p.y / 4 }), { x: 0, y: 0 });
    points.sort((a, b) => Math.atan2(a.y - center.y, a.x - center.x) - Math.atan2(b.y - center.y, b.x - center.x));
    const first = points.reduce((best, p, i) => p.x + p.y < points[best].x + points[best].y ? i : best, 0);
    return [...points.slice(first), ...points.slice(0, first)];
}
function detect(cv, image) {
    const src = cv.matFromImageData(image), gray = new cv.Mat(), blur = new cv.Mat(), edges = new cv.Mat(), threshold = new cv.Mat();
    const kernel = cv.Mat.ones(3, 3, cv.CV_8U);
    let best = null;
    try {
        cv.cvtColor(src, gray, cv.COLOR_RGBA2GRAY); cv.GaussianBlur(gray, blur, new cv.Size(5, 5), 0);
        cv.Canny(blur, edges, 40, 120); cv.morphologyEx(edges, edges, cv.MORPH_CLOSE, kernel);
        cv.threshold(blur, threshold, 0, 255, cv.THRESH_BINARY + cv.THRESH_OTSU);
        for (const mask of [edges, threshold]) {
            const contours = new cv.MatVector(), hierarchy = new cv.Mat();
            try {
                cv.findContours(mask, contours, hierarchy, cv.RETR_LIST, cv.CHAIN_APPROX_SIMPLE);
                for (let i = 0; i < contours.size(); i++) {
                    const contour = contours.get(i), polygon = new cv.Mat();
                    try {
                        const area = Math.abs(cv.contourArea(contour)), fraction = area / (image.width * image.height);
                        if (fraction < .12 || fraction > .96) continue;
                        cv.approxPolyDP(contour, polygon, .025 * cv.arcLength(contour, true), true);
                        if (polygon.rows !== 4 || !cv.isContourConvex(polygon)) continue;
                        const points = order(Array.from({ length: 4 }, (_, j) => ({ x: polygon.data32S[j * 2], y: polygon.data32S[j * 2 + 1] })));
                        const sides = points.map((p, j) => distance(p, points[(j + 1) % 4]));
                        const ratio = (sides[0] + sides[2]) / (sides[1] + sides[3]);
                        if (ratio < 1.22 || ratio > 2.05 || Math.min(...sides) < 45) continue;
                        if (Math.min(sides[0], sides[2]) / Math.max(sides[0], sides[2]) < .55 || Math.min(sides[1], sides[3]) / Math.max(sides[1], sides[3]) < .55) continue;
                        const cosine = points.map((p, j) => {
                            const a = points[(j + 3) % 4], b = points[(j + 1) % 4];
                            return Math.abs(((a.x - p.x) * (b.x - p.x) + (a.y - p.y) * (b.y - p.y)) / (distance(a, p) * distance(b, p)));
                        });
                        if (Math.max(...cosine) > .6) continue;
                        // Reject contours clipped by the camera boundary: four actual corners are required.
                        if (points.some(p => p.x < 2 || p.y < 2 || p.x > image.width - 3 || p.y > image.height - 3)) continue;
                        const score = fraction * (1 - Math.abs(ratio - 1.586) / 2) * (1 - Math.max(...cosine) / 2);
                        if (!best || score > best.score) best = { score, corners: points.map(p => ({ x: p.x / image.width, y: p.y / image.height })) };
                    } finally { contour.delete(); polygon.delete(); }
                }
            } finally { contours.delete(); hierarchy.delete(); }
        }
        return best;
    } finally { src.delete(); gray.delete(); blur.delete(); edges.delete(); threshold.delete(); kernel.delete(); }
}
function rectify(cv, image, corners) {
    const points = corners.map(p => ({ x: p.x * image.width, y: p.y * image.height }));
    const width = Math.min(2400, Math.round(Math.max(distance(points[0], points[1]), distance(points[2], points[3]))));
    const height = Math.round(width / 1.586);
    const src = cv.matFromImageData(image), dst = new cv.Mat();
    const from = cv.matFromArray(4, 1, cv.CV_32FC2, points.flatMap(p => [p.x, p.y]));
    const to = cv.matFromArray(4, 1, cv.CV_32FC2, [0, 0, width - 1, 0, width - 1, height - 1, 0, height - 1]);
    const transform = cv.getPerspectiveTransform(from, to);
    try {
        cv.warpPerspective(src, dst, transform, new cv.Size(width, height), cv.INTER_CUBIC, cv.BORDER_REPLICATE);
        return { width, height, data: new Uint8ClampedArray(dst.data) };
    } finally { src.delete(); dst.delete(); from.delete(); to.delete(); transform.delete(); }
}
self.onmessage = async ({ data: { id, operation, image, corners } }) => {
    try {
        await ready; const library = cv;
        const result = operation === 'detect' ? detect(library, image) : rectify(library, image, corners);
        self.postMessage({ id, result }, result?.data ? [result.data.buffer] : []);
    } catch { self.postMessage({ id, error: 'Card processing is unavailable. Try another photo.' }); }
};
