// Checkout page: card / PayPal switch, test cards, card number format, and no double submission.
// (The server is still protected by the unique CheckoutId, even if this script is bypassed.)
'use strict';

document.addEventListener('DOMContentLoaded', () => {
    const form = document.getElementById('checkout-form');
    if (!form) return;
    const card = document.getElementById('CardNumber');
    const expiry = document.getElementById('Expiry');
    const cvv = document.getElementById('Cvv');
    const brand = document.getElementById('card-brand');
    const btn = document.getElementById('confirm-payment');
    const panels = { Card: document.getElementById('pay-card'), PayPal: document.getElementById('pay-paypal') };

    // ---------- card or PayPal ----------
    function showMethod() {
        const method = form.querySelector('input[name="PaymentMethod"]:checked').value;
        for (const [name, panel] of Object.entries(panels)) panel.hidden = name !== method;
        // Disabled fields are not validated and not sent, so PayPal never carries card data.
        panels.Card.querySelectorAll('input').forEach(i => i.disabled = method !== 'Card');
        btn.textContent = method === 'Card' ? btn.dataset.card : btn.dataset.paypal;
    }
    form.querySelectorAll('input[name="PaymentMethod"]').forEach(r => r.addEventListener('change', showMethod));
    showMethod();

    // ---------- card number: brand + spaces (American Express is written 4-6-5, the others 4-4-4-4) ----------
    function brandOf(digits) {
        if (/^3[47]/.test(digits)) return 'Amex';
        if (/^4/.test(digits)) return 'Visa';
        if (/^(5[1-5]|2[2-7])/.test(digits)) return 'Mastercard';
        return '';
    }
    function formatCard() {
        let digits = card.value.replace(/\D/g, '');
        const name = brandOf(digits);
        digits = digits.slice(0, name === 'Amex' ? 15 : 16);
        const groups = name === 'Amex' ? [digits.slice(0, 4), digits.slice(4, 10), digits.slice(10)] : digits.match(/.{1,4}/g) || [];
        card.value = groups.filter(Boolean).join(' ');
        brand.textContent = name;
    }
    card.addEventListener('input', formatCard);
    expiry.addEventListener('input', () => {
        const d = expiry.value.replace(/\D/g, '').slice(0, 4);
        expiry.value = d.length > 2 ? d.slice(0, 2) + '/' + d.slice(2) : d;
    });

    // ---------- sandbox: one click fills in a test card ----------
    document.querySelectorAll('.js-test-card').forEach(b => b.addEventListener('click', () => {
        card.value = b.dataset.number;
        formatCard();
        expiry.value = '12/' + String((new Date().getFullYear() + 3) % 100).padStart(2, '0');
        cvv.value = brand.textContent === 'Amex' ? '1234' : '123';
        if (window.jQuery) [card, expiry, cvv].forEach(i => window.jQuery(i).valid());   // clears old messages
        btn.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
    }));

    // ---------- one submission only ----------
    form.addEventListener('submit', e => {
        // jQuery unobtrusive validation runs first; only lock the button when the form is valid.
        if (window.jQuery && !window.jQuery(form).valid()) return;
        if (form.dataset.submitted === 'true') { e.preventDefault(); return; }
        form.dataset.submitted = 'true';
        btn.disabled = true;
        btn.innerHTML = '<span class="spinner-border spinner-border-sm me-2"></span>Processing payment';
    });
    // Coming back with the browser's Back button (for example from PayPal): the form can be used again.
    window.addEventListener('pageshow', e => {
        if (!e.persisted) return;
        delete form.dataset.submitted;
        btn.disabled = false;
        showMethod();
    });
});
