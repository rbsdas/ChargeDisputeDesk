import { api, el, field, form } from '/ui.js';

const money = new Intl.NumberFormat('en-IL', { style: 'currency', currency: 'ILS' });
export const formatMoney = (amount) => money.format(amount);
export const formatTime = (value) => new Date(value).toLocaleString('en-GB', { dateStyle: 'medium', timeStyle: 'short' });

export const statusNames = {
  New: 'New',
  InReview: 'In Review',
  AwaitingSecondApproval: 'Awaiting Second Approval',
  Approved: 'Approved',
  Rejected: 'Rejected',
};
export const badge = (status) => el('span', { className: `badge ${status}` }, statusNames[status]);

export function table(headings, rows) {
  return el('div', { className: 'table-wrap' }, el('table', {},
    el('thead', {}, el('tr', {}, headings.map((heading) => el('th', { scope: 'col' }, heading)))),
    el('tbody', {}, rows)));
}

export async function customerView(main) {
  const list = el('div', {});

  async function refresh() {
    const disputes = await api('GET', '/api/disputes/mine');
    list.replaceChildren(disputes.length === 0
      ? el('p', { className: 'muted' }, 'You have not opened any disputes yet.')
      : table(['Merchant', 'Charge date', 'Amount', 'Reason', 'Submitted', 'Status'], disputes.map((d) => el('tr', {},
        el('td', {}, d.merchant),
        el('td', {}, d.chargeDate),
        el('td', { className: 'number' }, formatMoney(d.amountIls)),
        el('td', {}, d.reason),
        el('td', {}, formatTime(d.submittedAt)),
        el('td', {}, badge(d.status), d.rejectionReason ? el('div', { className: 'muted' }, d.rejectionReason) : null)))));
  }

  main.replaceChildren(
    el('section', { className: 'card' },
      el('h1', {}, 'Open a dispute'),
      form('Submit dispute', [
        el('div', { className: 'columns' },
          field('Merchant', 'merchant', { maxLength: 200 }),
          field('Charge date', 'chargeDate', { type: 'date' }),
          field('Amount (ILS)', 'amountIls', { type: 'number', min: '0.01', max: '1000000', step: '0.01' })),
        field('Reason', 'reason', { rows: 3, maxLength: 2000 }),
      ], async (values, node) => {
        await api('POST', '/api/disputes', { ...values, amountIls: Number(values.amountIls) });
        node.reset();
        await refresh();
      })),
    el('section', { className: 'card' }, el('h1', {}, 'My disputes'), list));
  await refresh();
}

export async function agentView(main) {
  const list = el('div', {});
  const status = el('select', {}, el('option', { value: '' }, 'All statuses'),
    Object.entries(statusNames).map(([value, name]) => el('option', { value }, name)));
  const search = el('input', { type: 'search', placeholder: 'Merchant, customer name or email' });
  let latest = 0;

  async function refresh() {
    const request = ++latest;
    const query = new URLSearchParams({ status: status.value, search: search.value });
    const disputes = await api('GET', `/api/disputes?${query}`);
    if (request !== latest) return; // a newer search has already started
    list.replaceChildren(disputes.length === 0
      ? el('p', { className: 'muted' }, 'No disputes match.')
      : table(['Merchant', 'Customer', 'Amount', 'Submitted', 'Status'], disputes.map((d) => el('tr', {},
        el('td', {}, d.merchant),
        el('td', {}, d.customerName, el('div', { className: 'muted' }, d.customerEmail)),
        el('td', { className: 'number' }, formatMoney(d.amountIls)),
        el('td', {}, formatTime(d.submittedAt)),
        el('td', {}, badge(d.status), ' ', d.isOverdue ? el('span', { className: 'badge overdue' }, 'Overdue') : null)))));
  }

  let timer;
  search.addEventListener('input', () => { clearTimeout(timer); timer = setTimeout(refresh, 250); });
  status.addEventListener('change', refresh);

  main.replaceChildren(el('section', { className: 'card' },
    el('h1', {}, 'Work queue'),
    el('div', { className: 'filters' }, el('label', {}, 'Status', status), el('label', {}, 'Search', search)),
    list));
  await refresh();
}
