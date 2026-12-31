// The picture of a product grows out of the list into its own page, and goes back again.
// This is the browser's own "view transition" between two pages (Chrome and Edge). Other browsers simply change the page.
// Loaded in <head>, because the new page must know what to do before it is drawn for the first time.
'use strict';

// The look that the visitor chose with the sun / moon button (site.js). Light is the normal one.
try { if (localStorage.getItem('freemarket-look') === 'dark') document.documentElement.dataset.bsTheme = 'dark'; } catch { /* storage is off: light */ }

(() => {
    const path = url => { try { return new URL(url, location.href).pathname.toLowerCase(); } catch { return ''; } };
    const isProduct = p => /^\/products\/details\/\d+$/.test(p);
    // The picture that links to this product and can be seen right now.
    const pictureOf = p => [...document.querySelectorAll('.nm-card-img')].find(a => {
        const r = a.getBoundingClientRect();
        return path(a.href) === p && r.width && r.bottom > 0 && r.top < innerHeight && r.right > 0 && r.left < innerWidth;
    });
    let marked = null;
    const mark = el => { if (el) { marked = el; el.style.viewTransitionName = 'product'; } };
    const clear = () => { if (marked) marked.style.viewTransitionName = ''; marked = null; };

    window.addEventListener('pageswap', e => {                     // this page is leaving
        const to = e.viewTransition && e.activation && path(e.activation.entry.url);
        if (!to || !isProduct(to)) return;
        const picture = pictureOf(to), own = document.querySelector('.nm-product-img');
        if (!picture) return;
        if (own) own.style.viewTransitionName = 'none';            // one name, one picture
        mark(picture);
    });
    window.addEventListener('pagereveal', e => {                   // this page is about to appear
        clear();
        const own = document.querySelector('.nm-product-img');
        if (own) own.style.viewTransitionName = '';
        const from = e.viewTransition && window.navigation && navigation.activation && navigation.activation.from;
        if (!from || own || !isProduct(path(from.url))) return;
        mark(pictureOf(path(from.url)));
        e.viewTransition.finished.finally(clear);
    });
})();
