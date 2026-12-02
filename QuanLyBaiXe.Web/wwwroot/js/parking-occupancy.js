(() => {
    let refreshing = false;
    async function refresh() {
        const current = document.querySelector("[data-parking-occupancy]");
        if (!current || refreshing || document.hidden) return;
        refreshing = true;
        try {
            const response = await fetch(current.dataset.refresh, { cache: "no-store" });
            if (!response.ok) return;
            const html = new DOMParser().parseFromString(await response.text(), "text/html");
            const updated = html.querySelector("[data-parking-occupancy]");
            if (updated && current.isConnected && current.textContent !== updated.textContent)
                current.replaceChildren(...updated.childNodes);
        } catch {
            // Giữ lần thống kê gần nhất khi kết nối tạm thời gián đoạn.
        } finally {
            refreshing = false;
        }
    }
    window.setInterval(refresh, 8000);
    document.addEventListener("visibilitychange", refresh);
})();
