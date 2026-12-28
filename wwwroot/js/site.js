(() => {
    const storageKey = "moto-mobi-theme";
    const root = document.documentElement;
    const button = document.querySelector("[data-theme-toggle]");
    root.dataset.theme = "dark";
    try {
        if (localStorage.getItem(storageKey) === "light") root.dataset.theme = "light";
    } catch {
        // Keep the workspace usable when the browser blocks storage.
    }

    const updateButton = () => {
        if (!button) return;
        const isDark = root.dataset.theme === "dark";
        button.textContent = isDark ? "☼" : "☾";
        button.setAttribute("aria-label", isDark ? "Activer le thème clair" : "Activer le thème sombre");
        button.setAttribute("aria-pressed", String(isDark));
    };

    updateButton();
    button?.addEventListener("click", () => {
        root.dataset.theme = root.dataset.theme === "dark" ? "light" : "dark";
        updateButton();
        try {
            localStorage.setItem(storageKey, root.dataset.theme);
        } catch {
            // The theme still applies until navigation.
        }
    });

    const menuToggle = document.querySelector("[data-workspace-menu]");
    const menu = document.getElementById("workspace-nav");
    if (!menuToggle || !menu) return;

    const setMenu = open => {
        menuToggle.setAttribute("aria-expanded", String(open));
        menuToggle.setAttribute("aria-label", open ? "Fermer le menu" : "Ouvrir le menu");
        menuToggle.firstElementChild.textContent = open ? "×" : "☰";
        menu.classList.toggle("is-open", open);
    };

    menuToggle.addEventListener("click", () => {
        const open = menuToggle.getAttribute("aria-expanded") !== "true";
        setMenu(open);
        if (open) menu.querySelector("a")?.focus();
    });
    document.addEventListener("keydown", event => {
        if (event.key === "Escape" && menuToggle.offsetWidth && menuToggle.getAttribute("aria-expanded") === "true") {
            setMenu(false);
            menuToggle.focus();
        }
    });
})();
