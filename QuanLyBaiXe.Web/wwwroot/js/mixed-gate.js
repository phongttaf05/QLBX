(() => {
    const panel = document.querySelector("[data-mixed-gate]");
    if (!panel) return;

    const preview = panel.querySelector("[data-mixed-frame]");
    const queue = panel.querySelector("[data-mixed-crops]");
    const status = panel.querySelector("[data-mixed-status]");
    const retry = panel.querySelector("[data-mixed-retry]");
    const captureForm = panel.querySelector("[data-mixed-analysis]");
    const isExit = panel.dataset.gateDirection === "exit";
    const barrierName = isExit ? "BARRIER RA: " : "BARRIER: ";
    const skip = panel.querySelector("[data-mixed-continue]");
    const crops = new Map();
    let connection;
    let busy = false;
    let heldVehicle = null;
    let barrierCycle = null;
    let reconnect = false;
    let submissionDone = Promise.resolve();
    const delay = ms => new Promise(resolve => setTimeout(resolve, ms));

    function captureData(id) {
        const data = new FormData(captureForm);
        data.set("captureId", id);
        return data;
    }

    function addCrop(reading) {
        const card = document.createElement("div");
        card.className = "border border-success rounded text-success p-1 text-start text-break small";
        const label = document.createElement("span");
        const vehicleType = { car: "ô tô", motorcycle: "xe máy" }[reading.vehicleType] ?? "chưa rõ";
        label.textContent = reading.plate + " - " + vehicleType;
        if (reading.vehiclePhoto) {
            const vehicleCard = document.createElement("span");
            vehicleCard.className = "d-block position-relative mb-1";
            const vehicle = document.createElement("img");
            vehicle.src = "data:image/jpeg;base64," + reading.vehiclePhoto;
            vehicle.alt = "Ảnh khối xe " + reading.plate;
            vehicle.className = "d-block w-100 rounded border border-success";
            vehicle.style.maxHeight = "9rem";
            vehicle.style.objectFit = "contain";
            label.className = "position-absolute top-0 start-0 m-1 px-1 rounded bg-dark fw-semibold";
            vehicleCard.append(vehicle, label);
            card.append(vehicleCard);
        } else {
            label.className = "d-block fw-semibold px-1 mb-1";
            card.append(label);
        }
        const image = document.createElement("img");
        image.src = "data:image/jpeg;base64," + reading.crop;
        image.alt = "Ảnh cắt biển " + reading.plate;
        image.className = "d-block img-fluid rounded mx-auto";
        image.style.maxHeight = "4rem";
        card.append(image);
        crops.get(reading.plate)?.remove();
        crops.delete(reading.plate);
        crops.set(reading.plate, card);
        queue.prepend(card);
        if (crops.size > 8) {
            const oldest = crops.keys().next().value;
            crops.get(oldest).remove();
            crops.delete(oldest);
        }
    }

    function setBarrier(open, label) {
        const indicator = document.querySelector("[data-mixed-barrier]");
        if (!indicator) return;
        indicator.classList.toggle("barrier-open", open);
        indicator.classList.toggle("barrier-closed", !open);
        const icon = document.createElement("i");
        icon.className = open ? "bi bi-door-open-fill me-1" : "bi bi-door-closed-fill me-1";
        indicator.replaceChildren(icon, barrierName + label);
    }

    function showPassage() {
        status.textContent = "Barrier đang mở. Xe đang đi qua…";
        const cycle = (async () => {
            await delay(2000);
            if (barrierCycle !== cycle) return;
            setBarrier(false, "ĐANG ĐÓNG");
            status.textContent = "Xe đã qua. Đang đóng barrier…";
            await delay(600);
            if (barrierCycle !== cycle) return;
            setBarrier(false, "ĐÃ ĐÓNG");
            status.textContent = "Barrier đã đóng. Đang quét xe tiếp theo.";
        })().finally(() => { if (barrierCycle === cycle) barrierCycle = null; });
        barrierCycle = cycle;
    }

    async function resumeGate() {
        const vehicle = heldVehicle;
        if (!vehicle || skip.disabled) return;
        skip.disabled = true;
        try {
            const response = await fetch(panel.dataset.resume, { method: "POST", body: captureData(vehicle.id) });
            if (!response.ok) throw new Error(await response.text());
            if (heldVehicle !== vehicle) return;
            heldVehicle = null;
            skip.classList.add("d-none");
            retry.classList.add("d-none");
            document.querySelector("[data-gate-actions]")?.remove();
            if (vehicle.allowPass) showPassage();
            else status.textContent = "Barrier vẫn đóng. Đang quét xe tiếp theo.";
            vehicle.finish();
        } catch (error) {
            status.textContent = error.message || "Chưa tiếp tục được camera.";
            retry.classList.remove("d-none");
            if (heldVehicle === vehicle) skip.disabled = false;
        }
    }

    async function holdVehicle(reading) {
        await submissionDone;
        if (!connection || connection.signal.aborted) return;
        let finish;
        const released = new Promise(resolve => { finish = resolve; });
        heldVehicle = { id: reading.id, plate: reading.plate, finish };
        if (reading.still) {
            preview.src = "data:image/jpeg;base64," + reading.still;
            preview.classList.remove("d-none");
        }
        setBarrier(false, "ĐANG ĐÓNG");
        status.textContent = "Xe " + reading.plate + " đang chờ. Đang đối chiếu dữ liệu…";
        skip.textContent = "Bỏ qua xe";
        skip.disabled = true;
        skip.classList.remove("d-none");
        document.querySelector("[data-gate-decision]")?.setAttribute("aria-busy", "true");
        await submit(captureForm.action, captureData(reading.id));
        await released;
    }

    async function streamCamera() {
        if (connection) return;
        connection = new AbortController();
        retry.classList.add("d-none");
        status.textContent = "Đang kết nối camera…";
        try {
            const response = await fetch(panel.dataset.stream, { signal: connection.signal, cache: "no-store" });
            if (!response.ok || !response.body || !response.headers.get("Content-Type")?.includes("application/x-ndjson"))
                throw new Error("Không kết nối được camera làn tổng hợp.");

            const reader = response.body.pipeThrough(new TextDecoderStream()).getReader();
            let buffer = "";
            let finished = false;
            let receivingFrames = false;
            while (true) {
                const { done, value } = await reader.read();
                if (done) break;
                buffer += value;
                const lines = buffer.split("\n");
                buffer = lines.pop();
                for (const line of lines) {
                    if (!line) continue;
                    const message = JSON.parse(line);
                    if (message.kind === "frame" && message.jpeg) {
                        preview.src = "data:image/jpeg;base64," + message.jpeg;
                        if (!receivingFrames) {
                            receivingFrames = true;
                            preview.classList.remove("d-none");
                            status.textContent = "Đang quét biển số để tự động đối chiếu.";
                        }
                    } else if (message.kind === "capture") {
                        addCrop(message);
                        if (barrierCycle) await barrierCycle;
                        if (!connection.signal.aborted) await holdVehicle(message);
                    } else if (message.kind === "end" || message.kind === "error") {
                        finished = true;
                        if (barrierCycle) await barrierCycle;
                        status.textContent = message.text;
                    }
                }
            }
            if (!finished) status.textContent = "Camera đã ngắt kết nối.";
        } catch (error) {
            if (error.name !== "AbortError")
                status.textContent = "Không kết nối được camera làn tổng hợp.";
        } finally {
            connection = null;
            retry.classList.remove("d-none");
            if (reconnect) {
                reconnect = false;
                streamCamera();
            }
        }
    }

    function replaceAnalysis(html) {
        const next = new DOMParser().parseFromString(html, "text/html");
        if (!next.querySelector("[data-mixed-gate]"))
            throw new Error("Phiên trực đã thay đổi. Hãy tải lại màn hình làn.");

        for (const selector of ["[data-gate-decision]", "[data-mixed-evidence]", "[data-mixed-barrier]", "[data-gate-notices]", "[data-parking-occupancy]"]) {
            const current = document.querySelector(selector);
            const updated = next.querySelector(selector);
            if (current && updated) current.replaceWith(updated);
        }
        const modalHost = document.querySelector("[data-gate-modals]");
        const nextModalHost = next.querySelector("[data-gate-modals]");
        if (modalHost && nextModalHost) {
            const currentModals = new Map([...modalHost.querySelectorAll(".modal[id]")].map(modal => [modal.id, modal]));
            const nextModals = new Map([...nextModalHost.querySelectorAll(".modal[id]")].map(modal => [modal.id, modal]));
            for (const modal of currentModals.values()) {
                const updated = nextModals.get(modal.id);
                const instance = bootstrap.Modal.getInstance(modal);
                const applyUpdate = () => {
                    instance?.dispose();
                    if (updated) modal.replaceWith(updated);
                    else modal.remove();
                };
                if (instance && modal.classList.contains("show")) {
                    modal.addEventListener("hidden.bs.modal", applyUpdate, { once: true });
                    instance.hide();
                } else {
                    applyUpdate();
                }
            }
            for (const [id, modal] of nextModals) {
                if (!currentModals.has(id)) modalHost.append(modal);
            }
        }
        document.dispatchEvent(new Event("gate-analysis-updated"));
    }

    async function submit(url, data) {
        if (busy) return;
        busy = true;
        let finishSubmission;
        submissionDone = new Promise(resolve => { finishSubmission = resolve; });
        const buttons = document.querySelectorAll(
            "[data-gate-decision] button:not(:disabled), [data-gate-modals] button[type=submit]:not(:disabled)"
        );
        buttons.forEach(button => { button.disabled = true; });
        try {
            const response = await fetch(url, { method: "POST", body: data });
            if (response.status === 409 && response.headers.get("X-Gate-Capture") === "parked" && heldVehicle) {
                heldVehicle.allowPass = false;
                setBarrier(false, "ĐÃ ĐÓNG");
                const warning = document.createElement("div");
                warning.className = "alert alert-warning";
                warning.setAttribute("role", "alert");
                warning.textContent = "Xe " + heldVehicle.plate +
                    " đã có lượt gửi trong bãi. Không thể tạo thêm lượt vào. Chọn Không cho vào để tiếp tục camera.";
                const decision = document.querySelector("[data-gate-decision]");
                decision?.replaceChildren(warning);
                decision?.classList.remove("d-none");
                status.textContent = "Xe " + heldVehicle.plate + " đã tồn tại trong bãi. Barrier đang đóng.";
                skip.textContent = "Không cho vào · Tiếp tục camera";
                skip.disabled = false;
                return;
            }
            if (!response.ok) throw new Error(await response.text());
            replaceAnalysis(await response.text());
            if (heldVehicle) {
                if (document.querySelector("[data-mixed-barrier].barrier-open")) {
                    const vehicle = heldVehicle;
                    vehicle.allowPass = true;
                    status.textContent = "Đang mở barrier…";
                    await delay(400);
                    if (heldVehicle === vehicle) {
                        skip.textContent = "Tiếp tục camera";
                        skip.disabled = false;
                        await resumeGate();
                    }
                } else {
                    if (document.querySelector('[data-car-park-full="true"]'))
                        status.textContent = "Hết chỗ ô tô. Barrier vẫn đóng.";
                    else if (document.querySelector("[data-gate-payment]"))
                        status.textContent = "Xe đang chờ thu phí. Barrier vẫn đóng.";
                    else
                        status.textContent = document.querySelector("[data-gate-confirm]")
                            ? "Đối chiếu xong. Xe đang chờ xác nhận mở barrier."
                            : "Barrier vẫn đóng. Kiểm tra kết quả hoặc bỏ qua xe.";
                }
            } else if (document.querySelector("[data-mixed-barrier].barrier-open")) {
                showPassage();
            }
        } catch (error) {
            const notices = document.querySelector("[data-gate-notices]");
            const alert = document.createElement("div");
            alert.className = "alert alert-danger";
            alert.setAttribute("role", "alert");
            alert.textContent = error.message || "Không xử lý được giao dịch tại làn.";
            notices?.replaceChildren(alert);
            document.querySelector("[data-gate-decision]")?.classList.remove("d-none");
            if (heldVehicle) status.textContent = "Barrier vẫn đóng. Kiểm tra lỗi hoặc bỏ qua xe.";
        } finally {
            busy = false;
            buttons.forEach(button => { button.disabled = false; });
            document.querySelector("[data-gate-decision]")?.removeAttribute("aria-busy");
            if (heldVehicle) skip.disabled = false;
            finishSubmission();
        }
    }

    document.addEventListener("submit", event => {
        const form = event.target;
        if (!form.closest("[data-gate-decision], [data-gate-modals], [data-mixed-evidence]")) return;
        event.preventDefault();
        if (busy) return;
        submit(form.action, new FormData(form));
        delete form.dataset.submitted;
        const pick = form.querySelector("[data-gate-pick]");
        if (pick) pick.disabled = false;
    });
    function disconnect() {
        connection?.abort();
        const vehicle = heldVehicle;
        heldVehicle = null;
        barrierCycle = null;
        vehicle?.finish();
        skip?.classList.add("d-none");
    }

    skip?.addEventListener("click", () => {
        if (!busy) resumeGate();
    });
    retry.addEventListener("click", () => {
        if (connection) {
            reconnect = true;
            disconnect();
        }
        else streamCamera();
    });
    window.addEventListener("pagehide", () => {
        reconnect = false;
        disconnect();
    });
    window.addEventListener("pageshow", event => { if (event.persisted) streamCamera(); });
    streamCamera();
})();
