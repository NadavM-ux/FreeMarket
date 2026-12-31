// AI shopping assistant (chat widget).
// The browser sends the question as JSON to OUR server (POST /Chat/Ask). The server calls the AI API,
// validates the product ids it returns and sends back database-backed product details.
'use strict';

document.addEventListener('DOMContentLoaded', () => {
    const panel = document.getElementById('chat-panel');
    if (!panel) return;

    const toggle = document.getElementById('chat-toggle');
    const messages = document.getElementById('chat-messages');
    const form = document.getElementById('chat-form');
    const input = document.getElementById('chat-input');
    const send = document.getElementById('chat-send');
    const urls = {
        ask: panel.dataset.askUrl,
        history: panel.dataset.historyUrl,
        clear: panel.dataset.clearUrl
    };
    let historyLoaded = false;
    let busy = false;

    // ---------- open / close ----------
    async function open(question) {
        panel.hidden = false;
        if (!historyLoaded) await loadHistory();
        input.focus();
        if (question) ask(question);
    }
    function close() { panel.hidden = true; }

    toggle.addEventListener('click', () => panel.hidden ? open() : close());
    document.getElementById('chat-close').addEventListener('click', close);
    document.querySelectorAll('.js-open-chat').forEach(b =>
        b.addEventListener('click', () => open(b.dataset.question)));
    document.querySelectorAll('#chat-suggestions button').forEach(b =>
        b.addEventListener('click', () => ask(b.textContent)));

    document.getElementById('chat-clear').addEventListener('click', async () => {
        await fetch(urls.clear, { method: 'POST', headers: { 'RequestVerificationToken': FreeMarket.token() } });
        messages.querySelectorAll('.nm-msg:not(:first-child), .nm-chat-products').forEach(el => el.remove());
    });

    // ---------- rendering (textContent only -> no HTML injection from AI text) ----------
    function bubble(text, kind) {
        const div = document.createElement('div');
        div.className = `nm-msg nm-msg-${kind}`;
        div.dir = 'auto';            // a Hebrew or Arabic message is shown right-to-left
        div.textContent = text;
        messages.appendChild(div);
        messages.scrollTop = messages.scrollHeight;
        return div;
    }

    function typing() {
        const div = document.createElement('div');
        div.className = 'nm-msg nm-msg-bot nm-typing';
        div.innerHTML = '<span></span><span></span><span></span>';
        messages.appendChild(div);
        messages.scrollTop = messages.scrollHeight;
        return div;
    }

    function el(tag, className, text) {
        const e = document.createElement(tag);
        if (className) e.className = className;
        if (text !== undefined) e.textContent = text;
        return e;
    }

    function productCards(products, canAddToCart) {
        const wrap = el('div', 'nm-chat-products');
        products.forEach(p => {
            const card = el('div', 'nm-chat-product');
            const img = el('img');
            img.src = p.photoUrl || p.cutoutUrl || p.imageUrl; img.alt = '';
            img.className = img.src.includes('/cut/') ? 'nm-cut' : 'nm-photo';
            card.appendChild(img);

            const info = el('div', 'flex-fill');
            const link = el('a', 'name', p.name);
            link.href = p.url;
            info.appendChild(link);

            const ul = el('ul');
            p.specs.forEach(s => ul.appendChild(el('li', '', s)));
            info.appendChild(ul);

            const meta = el('div', 'meta d-flex align-items-center gap-2 flex-wrap');
            const price = el('strong', '', FreeMarket.money(p.effectivePrice));
            meta.appendChild(price);
            if (p.discountPercent) {
                meta.appendChild(el('del', 'text-muted', FreeMarket.money(p.price)));
                meta.appendChild(el('span', 'badge nm-badge-sale', `-${p.discountPercent}%`));
            }
            meta.appendChild(el('span', p.stock > 0 ? 'text-success' : 'text-danger',
                p.stock > 0 ? `${p.stock} in stock` : 'Out of stock'));
            info.appendChild(meta);

            if (canAddToCart && p.stock > 0) {
                // Bonus: AI-assisted Add to Cart - only after the customer confirms.
                const btn = el('button', 'btn nm-btn-primary mt-1', 'Add to cart');
                btn.type = 'button';
                btn.addEventListener('click', async () => {
                    if (!confirm(`Add "${p.name}" (${FreeMarket.money(p.effectivePrice)}) to your cart?`)) return;
                    btn.disabled = true;
                    const res = await FreeMarket.addToCart(p.id, 1);
                    btn.textContent = res.ok ? 'Added' : 'Add to cart';
                    btn.disabled = res.ok;
                });
                info.appendChild(btn);
            }
            card.appendChild(info);
            wrap.appendChild(card);
        });
        messages.appendChild(wrap);
        messages.scrollTop = messages.scrollHeight;
    }

    // ---------- talking to the server ----------
    async function loadHistory() {
        historyLoaded = true;
        try {
            const res = await fetch(urls.history, { headers: { 'Accept': 'application/json' } });
            if (!res.ok) return;
            const turns = await res.json();
            turns.forEach(t => bubble(t.content, t.role === 'user' ? 'user' : 'bot'));
        } catch { /* history is optional */ }
    }

    async function ask(question) {
        question = (question || '').trim();
        if (!question || busy) return;
        busy = true;
        send.disabled = true;
        input.value = '';
        document.getElementById('chat-suggestions').style.display = 'none';

        bubble(question, 'user');
        const wait = typing();

        // POST /Chat/Ask  {"message": "..."}  ->  200 {reply, products[]}  or  4xx/5xx {error}
        const res = await FreeMarket.postJson(urls.ask, { message: question });
        wait.remove();

        if (res.ok && res.data) {
            bubble(res.data.reply, 'bot');
            if (res.data.products && res.data.products.length)
                productCards(res.data.products, res.data.canAddToCart);
        } else {
            const msg = (res.data && res.data.error) || 'The assistant is not available right now.';
            const code = res.status ? ` (HTTP ${res.status})` : '';
            bubble(`${msg}${code}\nYou can keep browsing and shopping as usual.`, 'error');
        }
        busy = false;
        send.disabled = false;
        input.focus();
    }

    form.addEventListener('submit', e => {
        e.preventDefault();
        ask(input.value);
    });

    // The question field on the home page: opens the chat and asks there.
    document.querySelectorAll('.js-ask-form').forEach(f => f.addEventListener('submit', e => {
        e.preventDefault();
        open(f.elements.question.value);
        f.reset();
    }));
});
