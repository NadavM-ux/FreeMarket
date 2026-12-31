// FreeMarket - login and register: show the password, and tick off the password rules while typing.
// The real checks are on the server (ViewModels/AccountViewModels.cs), this only helps while filling in the form.
'use strict';

document.querySelectorAll('.nm-peek').forEach(button => button.addEventListener('click', () => {
    const input = button.parentElement.querySelector('input'), show = input.type === 'password';
    input.type = show ? 'text' : 'password';
    button.setAttribute('aria-pressed', show);
    button.querySelector('i').className = show ? 'bi bi-eye-slash' : 'bi bi-eye';
    input.focus();
}));

const rules = document.querySelector('.nm-rules');
if (rules) {
    const input = document.getElementById('Password');
    const tests = { length: v => v.length >= 8, letter: v => /[A-Za-z]/.test(v), digit: v => /\d/.test(v) };
    const check = () => rules.querySelectorAll('[data-rule]').forEach(li => li.classList.toggle('ok', tests[li.dataset.rule](input.value)));
    input.addEventListener('input', check);
    check();
}
