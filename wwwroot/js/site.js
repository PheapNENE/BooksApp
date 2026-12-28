(function () {
    const STORAGE_KEY = 'bookapp-view-mode';
    const root = document.documentElement;

    function isMobileViewport() {
        return window.innerWidth < 768;
    }

    function isEffectiveMobile() {
        if (root.classList.contains('is-mobile-mode')) {
            return true;
        }
        if (isMobileViewport() && !root.classList.contains('force-desktop-mode')) {
            return true;
        }
        return false;
    }

    function syncViewModeUI() {
        const mobileActive = isEffectiveMobile();
        const toggleBtn = document.getElementById('btnToggleViewMode');
        if (!toggleBtn) return;

        const iconMobile = toggleBtn.querySelector('.mode-icon-mobile');
        const iconDesktop = toggleBtn.querySelector('.mode-icon-desktop');
        const label = toggleBtn.querySelector('.mode-toggle-label');

        toggleBtn.classList.toggle('is-active', mobileActive);

        if (mobileActive) {
            iconMobile?.classList.add('d-none');
            iconDesktop?.classList.remove('d-none');
            if (label) label.textContent = 'កុំព្យូទ័រ';
            toggleBtn.setAttribute('title', 'ប្ដូរទៅទម្រង់កុំព្យូទ័រ (Desktop Mode)');
        } else {
            iconMobile?.classList.remove('d-none');
            iconDesktop?.classList.add('d-none');
            if (label) label.textContent = 'ទម្រង់ទូរសព្ទ';
            toggleBtn.setAttribute('title', 'ប្ដូរទៅទម្រង់ទូរសព្ទ (Mobile Mode)');
        }
    }

    function closeMobileSheet() {
        const sheet = document.getElementById('mobileAccountSheet');
        const backdrop = document.getElementById('mobileAccountBackdrop');
        sheet?.classList.remove('open');
        sheet?.setAttribute('aria-hidden', 'true');
        backdrop?.classList.remove('open');
    }

    function toggleViewMode() {
        const currentlyMobile = isEffectiveMobile();

        if (currentlyMobile) {
            root.classList.remove('is-mobile-mode');
            if (isMobileViewport()) {
                root.classList.add('force-desktop-mode');
                try { localStorage.setItem(STORAGE_KEY, 'desktop'); } catch (e) { }
            } else {
                root.classList.remove('force-desktop-mode');
                try { localStorage.removeItem(STORAGE_KEY); } catch (e) { }
            }
        } else {
            root.classList.remove('force-desktop-mode');
            if (isMobileViewport()) {
                root.classList.remove('is-mobile-mode');
                try { localStorage.removeItem(STORAGE_KEY); } catch (e) { }
            } else {
                root.classList.add('is-mobile-mode');
                try { localStorage.setItem(STORAGE_KEY, 'mobile'); } catch (e) { }
            }
        }

        closeMobileSheet();
        syncViewModeUI();
    }

    document.addEventListener('DOMContentLoaded', function () {
        syncViewModeUI();

        document.querySelectorAll('[data-toggle-view-mode]').forEach(function (btn) {
            btn.addEventListener('click', toggleViewMode);
        });

        const btnAccount = document.getElementById('btnOpenMobileAccount');
        const sheet = document.getElementById('mobileAccountSheet');
        const backdrop = document.getElementById('mobileAccountBackdrop');

        btnAccount?.addEventListener('click', function () {
            const willOpen = !sheet?.classList.contains('open');
            sheet?.classList.toggle('open', willOpen);
            sheet?.setAttribute('aria-hidden', willOpen ? 'false' : 'true');
            backdrop?.classList.toggle('open', willOpen);
        });

        backdrop?.addEventListener('click', closeMobileSheet);

        document.addEventListener('keydown', function (e) {
            if (e.key === 'Escape') {
                closeMobileSheet();
            }
        });

        window.addEventListener('resize', syncViewModeUI);
    });
})();
