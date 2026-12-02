function bindGateCapture() {
    const form = document.querySelector("[data-gate-capture]");
    if (!form || form.dataset.bound) return;
    form.dataset.bound = "true";

    const input = form.querySelector("[data-gate-file]");
    const pick = form.querySelector("[data-gate-pick]");
    const status = form.querySelector("[data-gate-status]");
    const preview = document.querySelector("[data-gate-original]");
    let previewUrl;

    pick.addEventListener("click", () => input.click());
    input.addEventListener("change", () => {
        const file = input.files[0];
        if (!file) return;

        status.hidden = false;
        if (file.size === 0 || file.size > 10 * 1024 * 1024) {
            status.textContent = "Hãy chọn ảnh có dung lượng tối đa 10 MB.";
            input.value = "";
            return;
        }

        if (previewUrl) URL.revokeObjectURL(previewUrl);
        previewUrl = URL.createObjectURL(file);
        preview.src = previewUrl;
        preview.classList.remove("d-none");
        document.querySelector("[data-gate-empty]")?.classList.add("d-none");
        document.querySelector("[data-gate-crop]")?.classList.add("d-none");
        document.querySelector("[data-gate-decision]")?.classList.add("d-none");
        status.textContent = "Đang nhận dạng biển số…";
        form.requestSubmit();
    });

    form.addEventListener("submit", (event) => {
        if (form.dataset.submitted) {
            event.preventDefault();
            return;
        }
        form.dataset.submitted = "true";
        pick.disabled = true;
    });

}

bindGateCapture();
document.addEventListener("gate-analysis-updated", bindGateCapture);
window.addEventListener("pageshow", (event) => {
    if (!event.persisted) return;
    const form = document.querySelector("[data-gate-capture]");
    if (!form) return;
    delete form.dataset.submitted;
    form.querySelector("[data-gate-pick]").disabled = false;
});
