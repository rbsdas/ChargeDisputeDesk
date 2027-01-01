import { api, el, field, form } from '/ui.js';

const main = document.getElementById('main');
const userBar = document.getElementById('user-bar');

function showSignedOut() {
  userBar.hidden = true;
  main.replaceChildren(el('div', { className: 'columns' },
    el('section', { className: 'card' },
      el('h1', {}, 'Log in'),
      form('Log in', [
        field('Email', 'email', { type: 'email', autocomplete: 'username' }),
        field('Password', 'password', { type: 'password', autocomplete: 'current-password' }),
      ], async (values) => showSignedIn(await api('POST', '/api/auth/login', values)))),
    el('section', { className: 'card' },
      el('h1', {}, 'Create a customer account'),
      form('Sign up', [
        field('Full name', 'fullName', { maxLength: 100, autocomplete: 'name' }),
        field('Email', 'email', { type: 'email', autocomplete: 'email' }),
        field('Password (at least 8 characters)', 'password',
          { type: 'password', minLength: 8, autocomplete: 'new-password' }),
      ], async (values) => showSignedIn(await api('POST', '/api/auth/signup', values))))));
}

function showSignedIn(user) {
  userBar.hidden = false;
  document.getElementById('user-name').textContent = `${user.fullName} (${user.role})`;
  main.replaceChildren(el('section', { className: 'card' },
    el('h1', {}, user.role === 'Agent' ? 'Agent desk' : 'My disputes'),
    el('p', {}, 'You are signed in.')));
}

document.getElementById('logout').addEventListener('click', async () => {
  try {
    await api('POST', '/api/auth/logout');
  } finally {
    showSignedOut();
  }
});

try {
  showSignedIn(await api('GET', '/api/auth/me'));
} catch {
  showSignedOut();
}
