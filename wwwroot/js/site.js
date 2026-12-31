// FreeMarket - shared JavaScript helpers (no framework, plain fetch API).
'use strict';

const FreeMarket = (() => {
    /** Anti-forgery token rendered once in _Layout. Sent in a header with every JSON POST. */
    function token() {
        const input = document.querySelector('#af-token input[name="__RequestVerificationToken"]');
        return input ? input.value : '';
    }

    /** POST a JSON body and return { ok, status, data }. Network errors become status 0. */
    async function postJson(url, body) {
        try {
            const res = await fetch(url, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'Accept': 'application/json',
                    'RequestVerificationToken': token()
                },
                body: JSON.stringify(body)
            });
            let data = null;
            const type = res.headers.get('content-type') || '';
            if (type.includes('application/json')) data = await res.json();
            return { ok: res.ok, status: res.status, data };
        } catch (err) {
            return { ok: false, status: 0, data: { error: 'Network error - please check your connection.' } };
        }
    }

    function money(value) {
        return Number(value).toLocaleString('en-US', { style: 'currency', currency: 'ILS' });
    }

    function setCartCount(count) {
        const badge = document.getElementById('cart-count');
        if (!badge) return;
        badge.textContent = count;
        badge.dataset.count = count;
        badge.classList.remove('bump');
        void badge.offsetWidth;          // restart the CSS animation
        badge.classList.add('bump');
    }

    /** Small Bootstrap toast in the corner. */
    function toast(message, kind = 'success') {
        let host = document.getElementById('nm-toasts');
        if (!host) {
            host = document.createElement('div');
            host.id = 'nm-toasts';
            host.className = 'toast-container position-fixed top-0 end-0 p-3';
            host.style.zIndex = 1100;
            document.body.appendChild(host);
        }
        const el = document.createElement('div');
        el.className = `toast align-items-center text-bg-${kind} border-0`;
        el.setAttribute('role', 'status');
        el.innerHTML = '<div class="d-flex"><div class="toast-body"></div>' +
            '<button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast"></button></div>';
        el.querySelector('.toast-body').textContent = message;
        host.appendChild(el);
        const t = new bootstrap.Toast(el, { delay: 3500 });
        el.addEventListener('hidden.bs.toast', () => el.remove());
        t.show();
    }

    /** picture: the <img> that flies into the bag (see motion.js). */
    async function addToCart(productId, quantity = 1, picture = null) {
        const res = await postJson('/Cart/AddJson', { productId, quantity });
        if (res.ok) {
            if (FreeMarket.flyToBag) await FreeMarket.flyToBag(picture);
            setCartCount(res.data.count);
            toast(res.data.message || 'Added to your cart.');
        } else {
            toast((res.data && (res.data.message || res.data.error)) || 'Could not add this item.', 'danger');
        }
        return res;
    }

    /** Asks the server for the current number of items (GET /Cart/Count) and updates the badge. */
    async function refreshCartCount() {
        if (!document.getElementById('cart-count')) return;
        try {
            const res = await fetch('/Cart/Count', { headers: { 'Accept': 'application/json' } });
            if (res.ok) {
                const badge = document.getElementById('cart-count');
                const data = await res.json();
                badge.textContent = data.count;
                badge.dataset.count = data.count;
            }
        } catch (err) { /* offline: keep the number that is shown */ }
    }

    return { token, postJson, money, setCartCount, refreshCartCount, toast, addToCart };
})();

document.addEventListener('DOMContentLoaded', () => {
    // ---------- dark or light look (pages.js sets the saved one before the page is drawn) ----------
    const themeBtn = document.getElementById('theme-toggle'), page = document.documentElement;
    const nameTheme = () => themeBtn.setAttribute('aria-label', page.dataset.bsTheme === 'dark' ? 'Light look' : 'Dark look');
    themeBtn.addEventListener('click', () => {
        page.dataset.bsTheme = page.dataset.bsTheme === 'dark' ? 'light' : 'dark';
        try { localStorage.setItem('freemarket-look', page.dataset.bsTheme); } catch { /* private window: only this page changes */ }
        nameTheme();
    });
    nameTheme();

    // A POST form can be sent only once per page view (double clicks on Save / Pay / Register are ignored).
    document.querySelectorAll('form[method="post" i]').forEach(form => {
        form.addEventListener('submit', e => {
            if (form.dataset.sent === '1') { e.preventDefault(); return; }
            // Wait one tick: validation or a "data-confirm" question may still cancel this submit.
            setTimeout(() => { if (!e.defaultPrevented) form.dataset.sent = '1'; }, 0);
        });
    });
    window.addEventListener('pageshow', e => {
        document.querySelectorAll('form[data-sent]').forEach(f => delete f.dataset.sent);   // Back button
        // A page restored by the Back button is an old copy: its cart badge may be out of date.
        if (e.persisted) FreeMarket.refreshCartCount();
    });

    // Forms with data-confirm="question" ask before they are submitted (delete, cancel order...).
    document.querySelectorAll('form[data-confirm]').forEach(form => {
        form.addEventListener('submit', e => {
            if (!confirm(form.dataset.confirm)) e.preventDefault();
        });
    });

    // "Add to Cart" buttons on product cards: use JSON/AJAX instead of a full page reload.
    // (Without JavaScript the normal form POST still works.)
    document.querySelectorAll('form.js-add-to-cart').forEach(form => {
        form.addEventListener('submit', async e => {
            e.preventDefault();
            const btn = form.querySelector('button');
            btn.disabled = true;
            await FreeMarket.addToCart(parseInt(form.dataset.productId, 10), 1, form.closest('.nm-card')?.querySelector('a img'));
            btn.disabled = false;
        });
    });

    // Product details: copy the chosen quantity into the Add to Cart / Buy Now forms.
    const qty = document.getElementById('qty');
    if (qty) {
        const sync = () => document.querySelectorAll('.js-qty-target').forEach(i => i.value = qty.value);
        qty.addEventListener('input', sync);
        sync();
        // Add to Cart without leaving the page. A quantity that is not valid goes the normal way: the server answers with a message.
        const form = document.querySelector('form.js-add-details');
        form?.addEventListener('submit', async e => {
            const n = Number(qty.value);
            if (!Number.isInteger(n) || !qty.checkValidity()) return;
            e.preventDefault();
            const btn = form.querySelector('button');
            btn.disabled = true;
            await FreeMarket.addToCart(parseInt(form.elements.productId.value, 10), n, document.querySelector('.nm-product-img img:not([hidden])'));
            btn.disabled = false;
        });
    }
});
