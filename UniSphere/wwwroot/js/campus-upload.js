(() => {
    "use strict";
    const text = window.uiText || (key => key);
    document.querySelectorAll("input[data-image-preview]").forEach(input => {
        const preview = document.getElementById(input.dataset.imagePreview);
        const original = preview.getAttribute("src");
        const message = document.getElementById(input.dataset.imageMessage);
        let objectUrl;
        input.addEventListener("change", () => {
            if (objectUrl) URL.revokeObjectURL(objectUrl);
            input.setCustomValidity(""); message.textContent = "";
            const file = input.files[0];
            if (!file) { preview.src = original || ""; preview.hidden = !original; return; }
            if (file.size > 5 * 1024 * 1024 || !/\.(jpe?g|png|webp)$/i.test(file.name)) {
                input.setCustomValidity(text("Choose a JPG, PNG, or WebP image, up to 5 MB."));
                message.textContent = input.validationMessage; preview.hidden = true; return;
            }
            objectUrl = URL.createObjectURL(file); preview.src = objectUrl; preview.hidden = false;
            message.textContent = text("New image selected. It will replace the current image when you save.");
        });
    });
})();
