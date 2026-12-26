(() => {
    const toggle = document.querySelector('.menu-toggle');
    const menu = document.querySelector('.site-nav');

    if (toggle && menu) {
        const setMenu = open => {
            toggle.setAttribute('aria-expanded', String(open));
            toggle.setAttribute('aria-label', open ? 'Fermer le menu' : 'Ouvrir le menu');
            toggle.firstElementChild.textContent = open ? '×' : '☰';
            menu.classList.toggle('is-open', open);
        };

        toggle.addEventListener('click', () => {
            const open = toggle.getAttribute('aria-expanded') !== 'true';
            setMenu(open);
            if (open) menu.querySelector('a').focus();
        });

        document.addEventListener('keydown', event => {
            if (event.key === 'Escape' && toggle.getAttribute('aria-expanded') === 'true') {
                setMenu(false);
                toggle.focus();
            }
        });
    }

    document.querySelectorAll('.bike-photo').forEach(photo => {
        const showFallback = () => { photo.hidden = true; };
        photo.addEventListener('error', showFallback);
        if (photo.complete && !photo.naturalWidth) showFallback();
    });

    document.querySelector('[data-return-focus="true"]')?.focus();
})();
