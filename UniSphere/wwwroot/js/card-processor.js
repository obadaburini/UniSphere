/* University Card camera only. Uploaded files bypass document detection and cropping. */
window.CardProcessor = (() => {
    let worker, sequence = 0;
    const pending = new Map();
    function dispose() {
        worker?.terminate(); worker = null;
        for (const item of pending.values()) { clearTimeout(item.timer); item.reject(Error('Card processing stopped')); }
        pending.clear();
    }
    function request(operation, image, corners) {
        if (!worker) {
            worker = new Worker('/js/card-processor-worker.js');
            worker.onmessage = ({ data }) => {
                const item = pending.get(data.id); if (!item) return;
                pending.delete(data.id); clearTimeout(item.timer);
                data.error ? item.reject(Error(data.error)) : item.resolve(data.result);
            };
            worker.onerror = dispose;
        }
        return new Promise((resolve, reject) => {
            const id = ++sequence;
            const timer = setTimeout(() => { pending.delete(id); reject(Error('Card processing is unavailable. Try another photo.')); dispose(); }, 30000);
            pending.set(id, { resolve, reject, timer });
            worker.postMessage({ id, operation, image, corners }, [image.data.buffer]);
        });
    }
    function pixels(source, maximum) {
        const w = source.videoWidth || source.naturalWidth || source.width, h = source.videoHeight || source.naturalHeight || source.height;
        const scale = Math.min(1, maximum / Math.max(w, h));
        const canvas = document.createElement('canvas'); canvas.width = Math.round(w * scale); canvas.height = Math.round(h * scale);
        const context = canvas.getContext('2d', { willReadFrequently: true });
        context.drawImage(source, 0, 0, canvas.width, canvas.height);
        return context.getImageData(0, 0, canvas.width, canvas.height);
    }
    async function detect(source) { return request('detect', pixels(source, 640)); }
    async function process(source, corners) {
        const detected = corners ? { corners } : await detect(source);
        if (!detected) throw Error('Card boundary not found. Show all four corners on a contrasting background and try again.');
        const result = await request('rectify', pixels(source, 2400), detected.corners);
        const canvas = document.createElement('canvas'); canvas.width = result.width; canvas.height = result.height;
        canvas.getContext('2d').putImageData(new ImageData(result.data, result.width, result.height), 0, 0);
        const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', .94));
        if (!blob || blob.size > 5 * 1024 * 1024) throw Error('Choose a JPG, PNG, or WebP image up to 5 MB.');
        return blob;
    }
    window.addEventListener('pagehide', dispose);
    return { detect, process, pixels, dispose };
})();
