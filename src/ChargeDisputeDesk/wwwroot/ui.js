// Calls the API and turns problem details into an Error with a readable message.
export async function api(method, path, body) {
  const response = await fetch(path, {
    method,
    headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const text = await response.text();
  const data = text ? JSON.parse(text) : null;
  if (response.status === 401 && !path.startsWith('/api/auth/')) {
    location.reload(); // the session ended, so show the login page
  }
  if (!response.ok) {
    const fieldErrors = Object.values(data?.errors ?? {}).flat().join(' ');
    const error = new Error(fieldErrors || data?.detail || data?.title || 'Something went wrong. Try again.');
    error.status = response.status;
    throw error;
  }
  return data;
}

// Builds an element. Children are added as text, never as HTML, so user input cannot inject markup.
export function el(tag, props = {}, ...children) {
  const node = Object.assign(document.createElement(tag), props);
  node.append(...children.flat().filter((child) => child !== null && child !== undefined));
  return node;
}

export function field(label, name, props = {}) {
  const input = el(props.rows ? 'textarea' : 'input', { name, required: true, ...props });
  return el('label', {}, label, input);
}

// A form that disables its button while sending and shows any error inside itself.
export function form(buttonText, fields, onSubmit) {
  const message = el('p', { className: 'error', role: 'alert' });
  const button = el('button', { type: 'submit' }, buttonText);
  const node = el('form', {}, ...fields, message, button);
  node.addEventListener('submit', async (event) => {
    event.preventDefault();
    message.textContent = '';
    button.disabled = true;
    try {
      await onSubmit(Object.fromEntries(new FormData(node)), node);
    } catch (error) {
      message.textContent = error.message;
    } finally {
      button.disabled = false;
    }
  });
  return node;
}
