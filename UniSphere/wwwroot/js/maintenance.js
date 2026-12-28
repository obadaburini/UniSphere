(() => {
    'use strict';
    const form = document.getElementById('maintenance-create');
    if (!form) return;
    const building = form.querySelector('#BuildingId');
    const warning = document.getElementById('maintenance-similar-warning');
    const confirm = form.querySelector('#ConfirmSimilar');
    const photos = form.querySelector('#Photos');
    const previews = document.getElementById('maintenance-previews');
    const photoError = document.getElementById('maintenance-photo-error');
    const imageTypes = ['image/jpeg', 'image/png', 'image/webp'];
    const maxPhotoSize = 5 * 1024 * 1024;
    const validPhoto = file => file.size > 0 && file.size <= maxPhotoSize && imageTypes.includes(file.type);
    function setPhotos(files) {
        const transfer = new DataTransfer();
        files.forEach(file => transfer.items.add(file));
        photos.files = transfer.files;
        showPreviews();
    }
    const capturedPhotos = new Set();
    let retakePhoto;
    let urls = [], pending, timer;
    async function checkSimilar() {
        pending?.abort();
        pending = new AbortController();
        const data = new FormData(form), query = new URLSearchParams();
        ['BuildingId', 'Floor', 'RoomNumber', 'LocationType', 'Category'].forEach(key => query.set(key, data.get(key) || ''));
        if (!query.get('BuildingId') || !query.get('Category')) { warning.hidden = true; return; }
        try {
            const response = await fetch(`${form.dataset.similarUrl}?${query}`, { signal: pending.signal, headers: { Accept: 'application/json' } });
            if (response.ok) warning.hidden = !(await response.json()).hasSimilar;
        } catch (_) { /* The server repeats this check on submission. */ }
    }
    [building, form.querySelector('#Floor'), form.querySelector('#RoomNumber'), form.querySelector('#LocationType'), form.querySelector('#Category')].forEach(control => {
        control.addEventListener('input', () => {
            pending?.abort();
            warning.hidden = true;
            confirm.checked = false;
            clearTimeout(timer); timer = setTimeout(checkSimilar, 350);
        });
    });
    function showPreviews() {
        urls.forEach(URL.revokeObjectURL); urls = []; previews.replaceChildren();
        const selected = [...photos.files];
        const invalid = selected.length > 3 || selected.some(file => !validPhoto(file));
        photoError.hidden = !invalid;
        photos.setCustomValidity(invalid ? photoError.textContent : '');
        selected.slice(0, 3).forEach((file, index) => {
            const card = document.createElement('div'), image = document.createElement('img'), remove = document.createElement('button');
            const url = URL.createObjectURL(file); urls.push(url);
            image.src = url; image.alt = file.name; image.width = 320; image.height = 240;
            remove.type = 'button'; remove.className = 'btn btn-outline-danger btn-sm mt-2'; remove.textContent = previews.dataset.removeLabel;
            remove.hidden = typeof DataTransfer !== 'function';
            remove.addEventListener('click', () => setPhotos(selected.filter((_, i) => i !== index)));
            card.append(image, remove);
            if (isCaptured(file)) {
                const retake = document.createElement('button');
                retake.type = 'button';
                retake.className = 'btn btn-outline-primary btn-sm mt-2 ms-2';
                retake.textContent = previews.dataset.retakeLabel;
                retake.addEventListener('click', () => openCamera(index));
                card.append(retake);
            }
            previews.append(card);
        });
    }
    const fileKey = file => `${file.name}:${file.lastModified}:${file.size}`;
    const isCaptured = file => file && capturedPhotos.has(fileKey(file));
    photos.addEventListener('change', () => { capturedPhotos.clear(); showPreviews(); });
    window.addEventListener('pagehide', () => urls.forEach(URL.revokeObjectURL));

    const cameraControls = document.getElementById('maintenance-camera-controls');
    const nativeCamera = cameraControls.querySelector('[data-native-camera]');
    const cameraDialog = cameraControls.querySelector('dialog');
    const openButton = cameraControls.querySelector('[data-open-camera]');
    const takeButton = cameraControls.querySelector('[data-take-photo]');
    const video = cameraDialog.querySelector('video');
    const cameraStatus = cameraControls.querySelector('[data-camera-status]');
    const useNativeCamera = matchMedia('(pointer: coarse)').matches && 'capture' in nativeCamera;
    const canStream = typeof cameraDialog.showModal === 'function' && navigator.mediaDevices?.getUserMedia;
    let cameraRequest = 0;
    const stopCamera = () => {
        cameraRequest++;
        video.srcObject?.getTracks().forEach(track => track.stop());
        video.srcObject = null;
        takeButton.disabled = true;
    };
    const closeCamera = () => {
        stopCamera();
        if (cameraDialog.open) cameraDialog.close();
    };

    function addCapture(file) {
        if (!validPhoto(file)) {
            cameraStatus.textContent = photoError.textContent;
            return;
        }
        const selected = [...photos.files];
        if (retakePhoto != null && isCaptured(selected[retakePhoto])) selected[retakePhoto] = file;
        else if (selected.length < 3) selected.push(file);
        else { cameraStatus.textContent = cameraControls.dataset.limit; return; }
        capturedPhotos.add(fileKey(file));
        setPhotos(selected);
        cameraStatus.textContent = cameraControls.dataset.received;
    }

    async function openCamera(index = null) {
        if (index == null && photos.files.length >= 3) {
            cameraStatus.textContent = cameraControls.dataset.limit;
            return;
        }
        retakePhoto = index;
        cameraStatus.textContent = '';
        if (useNativeCamera) {
            nativeCamera.value = '';
            nativeCamera.click();
            return;
        }
        cameraDialog.showModal();
        const request = ++cameraRequest;
        try {
            const stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: { ideal: 'environment' } }, audio: false });
            if (!cameraDialog.open || request !== cameraRequest) {
                stream.getTracks().forEach(track => track.stop());
                return;
            }
            video.srcObject = stream;
            await video.play();
            if (request === cameraRequest) takeButton.disabled = false;
        } catch {
            if (request !== cameraRequest) return;
            closeCamera();
            cameraStatus.textContent = cameraControls.dataset.unavailable;
        }
    }

    if (typeof DataTransfer === 'function') {
        cameraControls.hidden = false;
        openButton.addEventListener('click', () => {
            if (useNativeCamera || canStream) void openCamera();
            else cameraStatus.textContent = cameraControls.dataset.unavailable;
        });
        nativeCamera.addEventListener('change', () => {
            if (nativeCamera.files[0]) addCapture(nativeCamera.files[0]);
        });
        cameraControls.querySelector('[data-close-camera]').addEventListener('click', closeCamera);
        cameraDialog.addEventListener('cancel', event => { event.preventDefault(); closeCamera(); });
        takeButton.addEventListener('click', () => {
            if (!video.videoWidth || !video.videoHeight) return;
            takeButton.disabled = true;
            const canvas = document.createElement('canvas');
            const scale = Math.min(1, 1920 / Math.max(video.videoWidth, video.videoHeight));
            canvas.width = Math.max(1, Math.round(video.videoWidth * scale));
            canvas.height = Math.max(1, Math.round(video.videoHeight * scale));
            const context = canvas.getContext('2d');
            if (!context) { closeCamera(); cameraStatus.textContent = cameraControls.dataset.unavailable; return; }
            context.drawImage(video, 0, 0, canvas.width, canvas.height);
            const request = cameraRequest;
            canvas.toBlob(blob => {
                if (request !== cameraRequest) return;
                closeCamera();
                if (blob) addCapture(new File([blob], `maintenance-${Date.now()}.jpg`, { type: 'image/jpeg' }));
                else cameraStatus.textContent = cameraControls.dataset.unavailable;
            }, 'image/jpeg', 0.85);
        });
        window.addEventListener('pagehide', closeCamera);
        document.addEventListener('visibilitychange', () => {
            if (document.hidden && cameraDialog.open) closeCamera();
        });
    }
    const button = form.querySelector('button[type=submit]');
    const originalButton = button.innerHTML;
    const status = form.querySelector('[data-processing-status]');
    const text = window.uiText || (key => key);
    let submitting = false;
    form.addEventListener('submit', async event => {
        if (!window.fetch) return;
        event.preventDefault();
        if (submitting || !form.reportValidity() || (window.jQuery?.fn?.valid && !window.jQuery(form).valid())) return;
        submitting = true;
        button.disabled = true;
        button.innerHTML = '<span class="spinner-border spinner-border-sm" aria-hidden="true"></span> ' + text('Saving report...');
        status.textContent = text('Saving your report. Please wait.');
        form.setAttribute('aria-busy', 'true');
        let committed = false;
        try {
            const options = { method: 'POST', body: new FormData(form), credentials: 'same-origin',
                headers: { Accept: 'application/json', 'X-UniSphere-Maintenance-Report': '1' } };
            const response = window.UniSphereFeedback
                ? await window.UniSphereFeedback.request(form.action, options, { label: text('Saving your report. Please wait.'), blocking: true, element: form, timeout: 120000 })
                : await fetch(form.action, options);
            if (!response.ok || response.redirected || !response.headers.get('content-type')?.includes('application/json')) throw Error('Unexpected maintenance response');
            const result = await response.json();
            if (result.saved === true && Number.isInteger(result.id) && typeof result.redirectUrl === 'string') {
                const destination = new URL(result.redirectUrl, location.href);
                if (destination.origin !== location.origin) throw Error('Unexpected maintenance destination');
                committed = true;
                form.dispatchEvent(new CustomEvent('unisphere:form-saved', { bubbles: true }));
                form.removeAttribute('aria-busy');
                status.textContent = text('Report saved successfully.');
                if (result.created === true && window.UniSphereFeedback)
                    await window.UniSphereFeedback.success(text('Your maintenance report was submitted successfully.'), text('Your maintenance report has been recorded. You can follow it in My maintenance reports.'));
                location.assign(destination.href);
                return;
            }
            if (result.saved !== false || !result.errors) throw Error('Invalid maintenance response');
            if (result.hasSimilar === true) warning.hidden = false;
            const messages = Object.values(result.errors).flat().filter(message => typeof message === 'string' && message.trim());
            const message = messages.join(' ') || (result.hasSimilar ? text('Please review the similar issue warning before submitting.') : text('Unable to save the report. Please check the form.'));
            window.UniSphereFeedback?.message(status, message, result.hasSimilar ? 'warning' : 'error');
            if (!window.UniSphereFeedback) status.textContent = message;
            for (const [name, errors] of Object.entries(result.errors)) {
                const field = [...form.querySelectorAll('[data-valmsg-for]')].find(node => node.dataset.valmsgFor === name);
                if (field) field.textContent = errors.join(' ');
            }
            if (result.hasSimilar) warning.scrollIntoView({ block: 'center', behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth' });
        } catch {
            if (committed) return;
            const message = text('The result could not be confirmed. Check My maintenance reports before trying again.');
            window.UniSphereFeedback?.message(status, message, 'error');
            if (!window.UniSphereFeedback) status.textContent = message;
        } finally {
            if (!committed) {
                submitting = false;
                button.disabled = false;
                button.innerHTML = originalButton;
                form.removeAttribute('aria-busy');
            }
        }
    });
    window.addEventListener('pageshow', () => { submitting = false; showPreviews(); button.disabled = !building.options.length || building.options.length === 1; });
})();
