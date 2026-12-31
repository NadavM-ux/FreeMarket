// FreeMarket - the 3D product view and everything that moves.
// The page is complete without this file: it only adds to what is already there.
'use strict';

(() => {
    const calm = window.matchMedia('(prefers-reduced-motion: reduce)');          // "show fewer animations" in Windows / iOS / Android
    const mouse = window.matchMedia('(hover: hover) and (pointer: fine)').matches;
    const can3d = 'WebGL2RenderingContext' in window && !(navigator.connection && navigator.connection.saveData);
    const clamp = (x, a, b) => Math.min(b, Math.max(a, x));
    const smooth = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };

    /** Starts the live view on top of a picture. Returns null when that is not possible: then the picture stays. */
    async function open3d(box, img) {
        const { ProductView, modelOf } = await import('../3d/viewer.js');        // loaded only when a page needs it
        const name = modelOf(img.currentSrc || img.src);
        if (!name) return null;
        await img.decode().catch(() => { });
        const view = new ProductView(box, img, name);
        return await view.start() ? view : null;
    }

    // ---------- product page: turn the product by hand ----------
    async function productPage() {
        const box = document.querySelector('.nm-product-img'), img = box && box.querySelector('.nm-drawing'), photo = box && box.querySelector('img:not(.nm-drawing)');
        if (!img) return;
        if (!photo) { await turnByHand(box, img); return; }                      // no photo: the 3D view starts by itself

        // The photo comes first. A button changes it for the 3D view and back.
        const swap = document.createElement('button');
        let view = null, busy = false;
        const show = in3d => { photo.hidden = in3d; img.hidden = !in3d; swap.innerHTML = in3d ? '<i class="bi bi-image"></i>Back to the photo' : '<i class="bi bi-box"></i>See it in 3D'; };
        swap.type = 'button'; swap.className = 'nm-3d-swap';
        swap.addEventListener('click', async () => {
            if (busy) return;
            if (view) { view.stop(); return; }
            busy = true; show(true); view = await turnByHand(box, img).catch(() => null); busy = false;
            if (!view) { show(false); swap.disabled = true; swap.textContent = '3D does not work on this device'; return; }
            const tidy = view.onstop;
            view.onstop = () => { tidy(); view = null; show(false); };
        });
        show(false); box.append(swap);
    }

    async function turnByHand(box, img) {
        const view = await open3d(box, img);
        if (!view) return null;
        const canvas = view.canvas;
        canvas.tabIndex = 0;
        canvas.setAttribute('role', 'application');
        canvas.setAttribute('aria-label', img.alt + ' in 3D. Use the arrow keys to turn it.');
        const note = box.parentElement.querySelector('.nm-pic-note'), before = note && note.innerHTML;
        if (note) note.textContent = (mouse ? 'Drag to turn it.' : 'Swipe to turn it.') + ' Illustration. The real product may differ slightly.';

        // One small turn there and back shows that it is not a photo.
        let hint = 0;
        const go = goal => { clearTimeout(hint); view.move(goal, calm.matches); };
        if (!calm.matches) {
            view.softness.yaw = 3.4;
            hint = setTimeout(() => { view.move({ yaw: -.55 }); hint = setTimeout(() => view.move({ yaw: 0 }), 950); }, 500);
        }

        // Drag with the mouse or a finger. A finger moving up or down still scrolls the page (touch-action in site.css).
        let grab = null;
        canvas.addEventListener('pointerdown', e => {
            if (e.button) return;
            canvas.setPointerCapture(e.pointerId);
            clearTimeout(hint);
            grab = { x: e.clientX, y: e.clientY, yaw: view.now.yaw, pitch: view.now.pitch, t: e.timeStamp, last: e.clientX, speed: 0 };
            view.softness.yaw = view.softness.pitch = 26;                        // follows the hand closely
            canvas.classList.add('grab');
        });
        canvas.addEventListener('pointermove', e => {
            if (!grab) return;
            const ms = Math.max(1, e.timeStamp - grab.t);
            grab.speed = grab.speed * .7 + (e.clientX - grab.last) / ms * .3; grab.last = e.clientX; grab.t = e.timeStamp;
            view.move({ yaw: grab.yaw - (e.clientX - grab.x) * .009, ...(e.pointerType === 'mouse' ? { pitch: grab.pitch + (e.clientY - grab.y) * .006 } : {}) });
        });
        const drop = e => {
            if (!grab) return;
            view.softness.yaw = view.softness.pitch = 6;                         // and rolls to a stop when it lets go
            if (!calm.matches && e.timeStamp - grab.t < 80) view.move({ yaw: view.goal.yaw - grab.speed * 1.6 });
            grab = null; canvas.classList.remove('grab');
        };
        canvas.addEventListener('pointerup', drop);
        canvas.addEventListener('pointercancel', drop);

        // Buttons and keys do the same things.
        const tools = document.createElement('div');
        tools.className = 'nm-3d-tools';
        const button = (icon, on, off, act) => {
            const b = document.createElement('button');
            b.type = 'button'; b.innerHTML = '<i class="bi"></i><span></span>';
            b.set = yes => { b.firstChild.className = 'bi ' + (yes ? icon[1] : icon[0]); b.lastChild.textContent = yes ? off : on; b.dataset.on = yes ? 1 : ''; };
            b.addEventListener('click', () => { b.set(!b.dataset.on); act(!!b.dataset.on); });
            b.set(false); tools.append(b);
            return b;
        };
        if (view.hasLid) button(['bi-laptop', 'bi-laptop'], 'Close the lid', 'Open the lid', shut => go({ lid: shut ? .03 : view.openLid, glow: shut ? 0 : 1 }));
        const zoom = button(['bi-zoom-in', 'bi-zoom-out'], 'Zoom in', 'Zoom out', near => { box.classList.toggle('nm-3d-near', near); go({ zoom: near ? 1.9 : 1 }); });
        box.append(tools);
        canvas.addEventListener('dblclick', () => zoom.click());
        canvas.addEventListener('keydown', e => {
            const { yaw, pitch } = view.goal;
            const goal = { ArrowLeft: { yaw: yaw + .35 }, ArrowRight: { yaw: yaw - .35 }, ArrowUp: { pitch: pitch + .15 }, ArrowDown: { pitch: pitch - .15 }, Home: { yaw: Math.round(yaw / (2 * Math.PI)) * 2 * Math.PI, pitch: 0 } }[e.key];
            if (goal) { e.preventDefault(); view.softness.yaw = view.softness.pitch = 8; go(goal); }
            else if (e.key === '+' || e.key === '-') { if ((e.key === '+') !== !!zoom.dataset.on) zoom.click(); }
        });
        view.onstop = () => { tools.remove(); box.classList.remove('nm-3d-near'); if (note) note.innerHTML = before; };
        new IntersectionObserver(([x]) => view.setVisible(x.isIntersecting)).observe(box);
        return view;
    }

    // ---------- product cards: the product turns towards the mouse ----------
    function cards() {
        if (!mouse || calm.matches) return;
        const alive = [];                                                        // the last few views stay ready
        document.querySelectorAll('.nm-card-img').forEach(box => {
            const img = box.querySelector('.nm-drawing');
            if (!img) return;
            let timer = 0, view = null, busy = false, over = false, at = null;
            const follow = () => { if (view && at) view.move({ yaw: (.5 - at.x) * 1.7, pitch: (at.y - .5) * .22 }); };
            box.addEventListener('pointerenter', () => {
                over = true;
                timer = setTimeout(async () => {
                    if (view || busy) return;
                    busy = true; view = await open3d(box, img).catch(() => null); busy = false;
                    if (!view) return;
                    view.onstop = () => { view = null; };
                    alive.push(view); if (alive.length > 4) alive.shift().stop();
                    if (over) follow();
                }, 90);
            });
            box.addEventListener('pointermove', e => { const r = box.getBoundingClientRect(); at = { x: (e.clientX - r.left) / r.width, y: (e.clientY - r.top) / r.height }; follow(); });
            box.addEventListener('pointerleave', () => { over = false; at = null; clearTimeout(timer); if (view) view.move({ yaw: 0, pitch: 0 }); });
        });
    }

    // ---------- add to cart: the picture flies into the bag ----------
    FreeMarket.flyToBag = img => {
        const bag = document.querySelector('.nm-bag');
        if (!img || !bag || calm.matches || !img.animate) return Promise.resolve();
        const a = img.getBoundingClientRect(), b = bag.getBoundingClientRect(), copy = img.cloneNode();
        copy.className = 'nm-fly ' + (img.classList.contains('nm-photo') ? 'nm-photo' : 'nm-cut');
        copy.alt = ''; copy.loading = 'eager';
        Object.assign(copy.style, { left: a.left + 'px', top: a.top + 'px', width: a.width + 'px', height: a.height + 'px', padding: getComputedStyle(img).padding });
        document.body.append(copy);
        const x = b.left + b.width / 2 - a.left - a.width / 2, y = b.top + b.height / 2 - a.top - a.height / 2, s = 26 / a.width;
        return copy.animate([
            { transform: 'none', opacity: 1 },
            { transform: `translate(${x * .45}px, ${y * .62 - 40}px) scale(${(1 + s) * .42}) rotate(-5deg)`, opacity: 1, offset: .5 },
            { transform: `translate(${x}px, ${y}px) scale(${s})`, opacity: .2 }
        ], { duration: 620, easing: 'cubic-bezier(.45, .05, .3, 1)' }).finished.catch(() => { }).then(() => copy.remove());
    };

    // ---------- checkout: the card fills in while you type and turns over for the security code ----------
    function payCard() {
        const card = document.getElementById('pay-preview');
        if (!card) return;
        const field = id => document.getElementById(id), part = name => card.querySelector('.js-' + name);
        const [number, expiry, cvv, holder] = ['CardNumber', 'Expiry', 'Cvv', 'CardHolder'].map(field);
        const empty = '•••• •••• •••• ••••';
        const cells = [...part('number').children];
        const fill = () => {
            const brand = document.getElementById('card-brand').textContent, text = number.value, shape = brand === 'Amex' ? '•••• •••••• •••••' : empty;
            for (let i = 0; i < cells.length; i++) {
                const now = text[i] || shape[i] || '';
                if (cells[i].textContent !== now) { cells[i].textContent = now; if (text[i] && !calm.matches) cells[i].animate([{ transform: 'translateY(-.5em)', opacity: 0 }, { transform: 'none', opacity: 1 }], { duration: 220, easing: 'ease-out' }); }
            }
            part('brand').textContent = brand;
            part('name').textContent = holder.value.trim() || 'Name on card';
            part('date').textContent = expiry.value || 'MM/YY';
            part('cvv').textContent = '•'.repeat(cvv.value.length) || (brand === 'Amex' ? '4 digits' : '3 digits');       // the code itself is never shown
        };
        [number, expiry, cvv, holder].forEach(i => i.addEventListener('input', fill));
        document.querySelectorAll('.js-test-card').forEach(b => b.addEventListener('click', () => setTimeout(fill)));     // after checkout.js has filled in the form
        cvv.addEventListener('focus', () => card.classList.add('back'));
        cvv.addEventListener('blur', () => card.classList.remove('back'));
        if (mouse && !calm.matches) {
            const lean = card.firstElementChild;
            card.addEventListener('pointermove', e => { const r = card.getBoundingClientRect(); lean.style.setProperty('--x', ((e.clientX - r.left) / r.width - .5).toFixed(3)); lean.style.setProperty('--y', ((e.clientY - r.top) / r.height - .5).toFixed(3)); });
            card.addEventListener('pointerleave', () => { lean.style.setProperty('--x', 0); lean.style.setProperty('--y', 0); });
        }
        fill();
    }

    document.addEventListener('DOMContentLoaded', () => {
        payCard();
        if (!can3d) return;
        productPage().catch(() => { });
        cards();
    });
})();
