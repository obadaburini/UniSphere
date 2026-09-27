(() => {
    'use strict';
    const form = document.querySelector('[data-report-form]'), dialog = document.querySelector('[data-camera-dialog]');
    if (!form || !dialog) return;
    const text = window.uiText || (key => key);
    const get = name => dialog.querySelector(`[data-camera-${name}]`);
    const video = get('video'), preview = get('preview'), stage = get('stage'), status = get('status');
    const guide = dialog.querySelector('[data-card-guide]'), capture = get('capture');
    const liveControls = dialog.querySelector('[data-live-controls]'), reviewControls = dialog.querySelector('[data-review-controls]');
    const input = form.querySelector('[data-image-input]'), fallback = form.querySelector('[data-camera-fallback]');
    const selectedPreview = form.querySelector('[data-selected-photo]'), notice = form.querySelector('[data-camera-notice]');
    const opener = form.querySelector('[data-camera-open]'), detector = window.CardReadiness.create();
    const cornerLayer = dialog.querySelector('[data-corner-layer]');
    let stream, timer, generation = 0, facing = 'environment', cardMode = false, blob, previewUrl, selectedUrl;
    let detecting = false, capturing = false, detected = null, smoothed = null, acceptedChange = false, uploadMode = false;
    const isCard = () => form.querySelector('[name="IsUniversityCard"]:checked')?.value === 'true';
    const sample = document.createElement('canvas'); sample.width = 240; sample.height = 151;
    const sampleContext = sample.getContext('2d', { willReadFrequently: true });
    function stop() {
        clearInterval(timer); timer = null;
        stream?.getTracks().forEach(track => track.stop()); stream = null;
        video.srcObject = null;
        get('torch').hidden = true; get('torch').setAttribute('aria-pressed', 'false');
    }
    function discard() {
        if (previewUrl) URL.revokeObjectURL(previewUrl);
        previewUrl = null; blob = null; preview.removeAttribute('src');
    }
    function close() {
        generation++; stop(); discard();
        if (dialog.open) dialog.close();
        document.body.classList.remove('lf-camera-open');
        opener.focus();
    }
    function moveCorners(corners) {
        const bounds = stage.getBoundingClientRect(), frame = guide.getBoundingClientRect();
        const scale = Math.max(bounds.width / video.videoWidth, bounds.height / video.videoHeight);
        const offsetX = (video.videoWidth * scale - bounds.width) / 2, offsetY = (video.videoHeight * scale - bounds.height) / 2;
        const points = corners ? corners.map(p => ({ x: p.x * video.videoWidth * scale - offsetX, y: p.y * video.videoHeight * scale - offsetY }))
            : [{x:frame.left-bounds.left,y:frame.top-bounds.top},{x:frame.right-bounds.left,y:frame.top-bounds.top},{x:frame.right-bounds.left,y:frame.bottom-bounds.top},{x:frame.left-bounds.left,y:frame.bottom-bounds.top}];
        smoothed = points.map((p, i) => smoothed ? { x: smoothed[i].x + (p.x - smoothed[i].x) * .45, y: smoothed[i].y + (p.y - smoothed[i].y) * .45 } : p);
        cornerLayer.querySelectorAll('i').forEach((corner, i) => corner.style.transform = `translate(${smoothed[i].x}px,${smoothed[i].y}px) translate(-50%,-50%)`);
        cornerLayer.querySelector('polygon').setAttribute('points', corners ? smoothed.map(p => `${p.x},${p.y}`).join(' ') : '');
        return points.every(p => p.x >= 0 && p.y >= 0 && p.x <= bounds.width && p.y <= bounds.height);
    }
    // Translate the visible guide back to the camera's original pixels (object-fit: cover).
    function sourceRect() {
        if (!cardMode) return [0, 0, video.videoWidth, video.videoHeight];
        const bounds = stage.getBoundingClientRect(), frame = guide.getBoundingClientRect();
        const scale = Math.max(bounds.width / video.videoWidth, bounds.height / video.videoHeight);
        const offsetX = (video.videoWidth * scale - bounds.width) / 2;
        const offsetY = (video.videoHeight * scale - bounds.height) / 2;
        return [(frame.left - bounds.left + offsetX) / scale, (frame.top - bounds.top + offsetY) / scale, frame.width / scale, frame.height / scale];
    }
    async function assess() {
        if (!dialog.open || !cardMode || !stream || video.readyState < 2 || detecting || capturing) return;
        const token = generation; detecting = true;
        try {
            const candidate = await window.CardProcessor.detect(video);
            if (token !== generation || !stream || capturing) return;
            detected = candidate?.corners || null;
            const visible = moveCorners(detected);
            sampleContext.drawImage(video, ...sourceRect(), 0, 0, sample.width, sample.height);
            const result = detector.analyze(sampleContext.getImageData(0, 0, sample.width, sample.height), visible ? detected : null);
            guide.dataset.ready = String(result.ready);
            cornerLayer.dataset.ready = String(result.ready);
            if (status.textContent !== text(result.message)) status.textContent = text(result.message);
            if (result.ready) { await new Promise(resolve => setTimeout(resolve, 200)); if(token===generation && stream && !capturing) capturePhoto(); }
        } catch { if(token===generation) { clearInterval(timer); status.textContent = text('Card processing is unavailable. Try another photo.'); } }
        finally { detecting = false; }
    }
    async function start() {
        const token = ++generation; stop(); discard(); detector.reset(); detected=null; smoothed=null; capturing=false; uploadMode=false;
        guide.dataset.ready = 'false'; preview.hidden = true; video.hidden = false;
        guide.hidden = !cardMode; liveControls.hidden = false; reviewControls.hidden = true;
        cornerLayer.hidden = !cardMode; get('retake').textContent=text('Retake');
        capture.disabled = false; capture.hidden=false; get('switch').hidden = true;
        status.textContent = text('Starting camera...');
        try {
            if (!window.isSecureContext) throw Error('Camera access requires HTTPS. Use a secure connection or choose an image.');
            if (!navigator.mediaDevices?.getUserMedia) throw Error('Camera unavailable. Choose an image or use the device camera.');
            const acquired = await navigator.mediaDevices.getUserMedia({ audio: false, video: { facingMode: { ideal: facing }, width: { ideal: 1920 }, height: { ideal: 1080 } } });
            if (token !== generation || !dialog.open) { acquired.getTracks().forEach(track => track.stop()); return; }
            stream = acquired; video.srcObject = acquired;
            await video.play();
            if (token !== generation) return;
            status.textContent = text(cardMode ? 'Move the card inside the frame' : 'Keep the item in view and capture a clear photo.');
            const track = stream.getVideoTracks()[0];
            try { get('torch').hidden = !track.getCapabilities?.().torch; } catch { get('torch').hidden = true; }
            track.addEventListener('ended', () => {
                if (token === generation) { stop(); status.textContent = text('Camera unavailable. Choose an image or use the device camera.'); }
            });
            if (cardMode) { moveCorners(null); status.textContent=text('Searching for card'); timer = setInterval(assess, 400); }
            try {
                const devices = await navigator.mediaDevices.enumerateDevices();
                if (token === generation) get('switch').hidden = devices.filter(device => device.kind === 'videoinput').length < 2;
            } catch { /* Switching is optional. */ }
        } catch (error) {
            if (token !== generation) return;
            stop(); status.textContent = text(!window.isSecureContext ? 'Camera access requires HTTPS. Use a secure connection or choose an image.' : error.name==='NotAllowedError' ? 'Camera permission was denied. Allow access or choose an image.' : 'Camera unavailable. Choose an image or use the device camera.');
        }
    }
    function open() {
        if (typeof dialog.showModal !== 'function') { fallback.click(); return; }
        cardMode = isCard();
        dialog.dataset.mode = cardMode ? 'card' : 'item';
        dialog.querySelector('#camera-title').textContent = text(cardMode ? 'Place the card inside the frame' : 'Photograph your item');
        dialog.querySelector('#camera-instruction').textContent = text(cardMode ? 'Make sure the details are clear and there is no glare' : 'Keep the item in view and capture a clear photo.');
        dialog.querySelector('[data-readiness-note]').hidden = !cardMode;
        dialog.showModal(); document.body.classList.add('lf-camera-open'); start();
    }
    async function capturePhoto() {
        if(capturing) return;
        if (!stream || video.readyState < 2 || !video.videoWidth) { status.textContent = text('Camera unavailable. Choose an image or use the device camera.'); return; }
        const token = generation, rect = [0,0,video.videoWidth,video.videoHeight], canvas = document.createElement('canvas');
        const scale = Math.min(1, 1920 / Math.max(rect[2], rect[3]));
        canvas.width = Math.max(1, Math.round(rect[2] * scale)); canvas.height = Math.max(1, Math.round(rect[3] * scale));
        canvas.getContext('2d').drawImage(video, ...rect, 0, 0, canvas.width, canvas.height);
        capturing=true; capture.disabled = true; status.textContent=text('Processing photo...');
        try {
            const captured = cardMode ? await window.CardProcessor.process(canvas) : await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', .92));
            if (token !== generation || !dialog.open) return;
            if (!captured || captured.size > 5 * 1024 * 1024) throw Error('Capture failed');
            showPreview(captured);
        } catch (error) { if(token===generation) { detector.reset(); detected=null; status.textContent = text(cardMode ? error.message : 'Photo could not be captured. Try again or choose an image.'); } }
        finally { capture.disabled = false; capturing=false; }
    }
    capture.addEventListener('click', capturePhoto);
    function showPreview(captured) {
        stop(); discard(); blob=captured; previewUrl=URL.createObjectURL(blob); preview.src=previewUrl;
        preview.hidden=false;video.hidden=true;guide.hidden=true;cornerLayer.hidden=true;liveControls.hidden=true;reviewControls.hidden=false;
        status.textContent=text('Review your photo before using it');get('use').focus();
    }
    function assign(file) {
        if (!file || file.size > 5 * 1024 * 1024 || !['image/jpeg', 'image/png', 'image/webp'].includes(file.type)) {
            notice.textContent = text('Choose a JPG, PNG, or WebP image up to 5 MB.'); return false;
        }
        try {
            const transfer = new DataTransfer(); transfer.items.add(file); input.files = transfer.files;
            acceptedChange = true;
            input.dispatchEvent(new Event('change', { bubbles: true })); return true;
        } catch { notice.textContent = text('Use Choose image to attach a photo in this browser.'); return false; }
    }
    // Uploads preserve the full frame. Boundary detection belongs exclusively to the camera.
    async function normalizeUpload(file) {
        let url;
        try {
            if(file.size>5*1024*1024 || !/\.(jpe?g|png|webp|heic|heif)$/i.test(file.name))throw Error('Choose a JPG, PNG, or WebP image up to 5 MB.');
            if(file.type && !['image/jpeg','image/jpg','image/png','image/webp','image/heic','image/heif','image/heic-sequence','image/heif-sequence','application/octet-stream'].includes(file.type.toLowerCase()))throw Error('Choose a JPG, PNG, or WebP image up to 5 MB.');
            const signature=new Uint8Array(await file.slice(0,32).arrayBuffer());
            const ascii=(start,end)=>String.fromCharCode(...signature.slice(start,end));
            if(!((signature[0]===255 && signature[1]===216 && signature[2]===255)
                || (signature[0]===137 && ascii(1,4)==='PNG' && signature[4]===13 && signature[5]===10 && signature[6]===26 && signature[7]===10)
                || (ascii(0,4)==='RIFF' && ascii(8,12)==='WEBP') || ascii(4,8)==='ftyp'))throw Error('This photo could not be decoded. Export a new JPEG or PNG and try again.');
            url=URL.createObjectURL(file);const image=new Image();image.src=url;await image.decode();
            if(image.naturalWidth>12000 || image.naturalHeight>12000 || image.naturalWidth*image.naturalHeight>60_000_000)throw Error('This photo is too large to process. Choose an image up to 60 megapixels.');
            const canvas=document.createElement('canvas'),scale=Math.min(1,2400/Math.max(image.naturalWidth,image.naturalHeight));
            canvas.width=Math.round(image.naturalWidth*scale);canvas.height=Math.round(image.naturalHeight*scale);
            const context=canvas.getContext('2d');context.fillStyle='#fff';context.fillRect(0,0,canvas.width,canvas.height);
            context.drawImage(image,0,0,canvas.width,canvas.height);
            const converted=await new Promise(resolve=>canvas.toBlob(resolve,'image/jpeg',.94));
            if(!converted || converted.size>5*1024*1024)throw Error('Choose a JPG, PNG, or WebP image up to 5 MB.');
            return new File([converted],'phone-photo.jpg',{type:'image/jpeg'});
        } catch(error) {throw Error(/\.hei[cf]$/i.test(file.name) ? 'This HEIC/HEIF photo cannot be decoded here. Export it as JPEG or PNG, or use Take Photo.' : error.name==='EncodingError' ? 'This photo could not be decoded. Export a new JPEG or PNG and try again.' : error.message);}
        finally {if(url)URL.revokeObjectURL(url);}
    }
    get('use').addEventListener('click', () => {
        if (!blob) return;
        if (assign(new File([blob], 'camera-photo.jpg', { type: 'image/jpeg' }))) close();
        else status.textContent = notice.textContent;
    });
    async function processUpload(file) {
        const token=++generation;stop();discard();cardMode=true;uploadMode=true;
        if(!dialog.open)dialog.showModal();document.body.classList.add('lf-camera-open');
        dialog.dataset.mode='upload';dialog.querySelector('[data-readiness-note]').hidden=true;
        dialog.querySelector('#camera-title').textContent=text('Review your university card');
        dialog.querySelector('#camera-instruction').textContent=text('Check that the card details are readable. The full image will be used.');
        video.hidden=true;preview.hidden=true;guide.hidden=true;cornerLayer.hidden=true;liveControls.hidden=true;reviewControls.hidden=true;
        status.textContent=text('Processing photo...');
        try {
            const processed=await normalizeUpload(file);
            if(token!==generation || !dialog.open)return;
            showPreview(processed);get('retake').textContent=text('Choose Another');
        } catch(error) {
            if(token!==generation)return;
            status.textContent=text(/\.hei[cf]$/i.test(file?.name || '') ? 'This HEIC/HEIF photo cannot be decoded here. Export it as JPEG or PNG, or use Take Photo.' : error.message==='The source image cannot be decoded.' ? 'This photo could not be decoded. Export a new JPEG or PNG and try again.' : error.message);
            liveControls.hidden=false;capture.hidden=true;get('switch').hidden=true;
        }
    }
    input.addEventListener('change', () => {
        if (selectedUrl) URL.revokeObjectURL(selectedUrl);
        selectedUrl = null; selectedPreview.hidden = true; selectedPreview.removeAttribute('src'); notice.textContent = '';
        const file = input.files?.[0];
        if(acceptedChange) acceptedChange=false;
        else if(file && isCard()) { input.value='';form.querySelector('[data-file-name]').textContent=text('No image selected');processUpload(file);return; }
        else if(file && /\.hei[cf]$/i.test(file.name)) {
            const original=file;normalizeUpload(file).then(converted=>{if(input.files?.[0]===original)assign(converted);}).catch(error=>{if(input.files?.[0]===original)notice.textContent=text(error.message);});return;
        }
        if (file && file.size <= 5 * 1024 * 1024 && ['image/jpeg', 'image/png', 'image/webp'].includes(file.type)) {
            selectedUrl = URL.createObjectURL(file); selectedPreview.src = selectedUrl; selectedPreview.hidden = false;
        }
    });
    fallback.addEventListener('change', async () => {
        const file=fallback.files?.[0];fallback.value='';if(!file)return;
        if(isCard())processUpload(file);
        else {try{assign(/\.hei[cf]$/i.test(file.name)?await normalizeUpload(file):file);}catch(error){notice.textContent=text(error.message);}}
    });
    opener.addEventListener('click', open);
    form.querySelectorAll('[name="IsUniversityCard"]').forEach(radio => radio.addEventListener('change', () => {
        if(isCard() && input.files?.length)input.dispatchEvent(new Event('change',{bubbles:true}));
    }));
    get('retake').addEventListener('click', () => {if(uploadMode){close();input.click();}else start();});
    get('close').addEventListener('click', close);
    dialog.addEventListener('cancel', event => { event.preventDefault(); close(); });
    dialog.addEventListener('close', () => { if(dialog.open)return;generation++; stop(); discard(); document.body.classList.remove('lf-camera-open'); });
    get('gallery').addEventListener('click', () => { close(); input.click(); });
    get('native').addEventListener('click', () => { close(); fallback.click(); });
    get('switch').addEventListener('click', () => { facing = facing === 'environment' ? 'user' : 'environment'; start(); });
    get('torch').addEventListener('click', async () => {
        const button = get('torch'), track = stream?.getVideoTracks()[0], token = generation;
        if (!track) return;
        try { const enabled = button.getAttribute('aria-pressed') !== 'true'; await track.applyConstraints({ advanced: [{ torch: enabled }] }); if (token === generation) button.setAttribute('aria-pressed', String(enabled)); }
        catch { if (token === generation) { button.hidden = true; status.textContent = text('Flash is unavailable on this camera'); } }
    });
    document.addEventListener('visibilitychange', () => { if (document.hidden && dialog.open) close(); });
    window.addEventListener('pagehide', () => { close(); if (selectedUrl) URL.revokeObjectURL(selectedUrl); selectedUrl = null; });
    window.addEventListener('pageshow', () => { if (input.files?.length) {acceptedChange=true;input.dispatchEvent(new Event('change', { bubbles: true }));} });
})();
