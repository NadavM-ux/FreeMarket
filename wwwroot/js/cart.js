// Cart page: change quantities with JSON requests; the server validates stock and returns new totals.
'use strict';

document.addEventListener('DOMContentLoaded', () => {
    const errorBox = document.getElementById('cart-error');

    function showError(msg) {
        if (!errorBox) return;
        errorBox.textContent = msg || '';
        errorBox.classList.toggle('d-none', !msg);
    }

    async function update(row, quantity) {
        const productId = parseInt(row.dataset.productId, 10);
        const input = row.querySelector('input[name="quantity"]');
        row.classList.add('nm-updating');

        const res = await FreeMarket.postJson('/Cart/UpdateJson', { productId, quantity });
        row.classList.remove('nm-updating');
        const d = res.data || {};

        if (res.status === 0) { showError(d.error); return; }
        if (d.total === undefined) {
            // No totals in the answer (e.g. you logged in / out in another tab, so this page is out of date).
            showError(d.message || 'Could not update the cart. Please reload the page and try again.');
            input.value = input.defaultValue;
            return;
        }
        input.defaultValue = d.quantity;
        if (!res.ok) {
            showError(d.message || 'Could not update the quantity.');
            input.value = d.quantity;          // roll back to the server value
        } else {
            showError(null);
            input.value = d.quantity;
        }
        row.querySelector('.js-line-total').textContent = FreeMarket.money(d.lineTotal);
        row.querySelector('.js-line-problem').textContent = d.problem || '';
        document.getElementById('cart-subtotal').textContent = FreeMarket.money(d.subtotal);
        document.getElementById('cart-discount').textContent = '-' + FreeMarket.money(d.discount);
        document.querySelectorAll('.js-cart-total').forEach(e => e.textContent = FreeMarket.money(d.total));   // heading + summary
        FreeMarket.setCartCount(d.count);
    }

    document.querySelectorAll('#cart-lines .nm-bag-line').forEach(row => {
        const input = row.querySelector('input[name="quantity"]');
        row.querySelector('.js-dec').addEventListener('click', () => {
            const v = Math.max(1, (parseInt(input.value, 10) || 1) - 1);
            update(row, v);
        });
        row.querySelector('.js-inc').addEventListener('click', () => {
            update(row, (parseInt(input.value, 10) || 0) + 1);
        });
        input.addEventListener('change', () => {
            const v = parseInt(input.value, 10);
            if (!Number.isInteger(v) || v < 1) { showError('Quantity must be at least 1. Use Remove to delete an item.'); input.value = 1; return; }
            update(row, v);
        });
        row.querySelector('form.js-qty').addEventListener('submit', e => e.preventDefault());
    });
});
