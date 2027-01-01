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
  const tiles = el('div', { className: 'tiles' });
  const detail = el('section', { className: 'card', hidden: true });
  const list = el('div', {});
  const status = el('select', {}, el('option', { value: '' }, 'All statuses'),
    Object.entries(statusNames).map(([value, name]) => el('option', { value }, name)));
  const search = el('input', { type: 'search', placeholder: 'Merchant, customer name or email' });
  let latest = 0;

  async function refreshDashboard() {
    const figures = await api('GET', '/api/dashboard');
    const tile = (label, value) => el('div', { className: 'card tile' }, el('strong', {}, String(value)), label);
    tiles.replaceChildren(
      tile('Open disputes', figures.openCount),
      tile('Total open amount', formatMoney(figures.openTotalIls)),
      tile('Overdue (more than 7 days)', figures.overdueCount));
  }

  async function refreshList() {
    const request = ++latest;
    const query = new URLSearchParams({ status: status.value, search: search.value });
    const disputes = await api('GET', `/api/disputes?${query}`);
    if (request !== latest) return; // a newer search has already started
    list.replaceChildren(disputes.length === 0
      ? el('p', { className: 'muted' }, 'No disputes match.')
      : table(['Merchant', 'Customer', 'Amount', 'Submitted', 'Status', ''], disputes.map((d) => el('tr', {},
        el('td', {}, d.merchant),
        el('td', {}, d.customerName, el('div', { className: 'muted' }, d.customerEmail)),
        el('td', { className: 'number' }, formatMoney(d.amountIls)),
        el('td', {}, formatTime(d.submittedAt)),
        el('td', {}, badge(d.status), ' ', d.isOverdue ? el('span', { className: 'badge overdue' }, 'Overdue') : null),
        el('td', {}, el('button', {
          type: 'button', className: 'secondary', ariaLabel: `Review ${d.merchant}`, onclick: () => showDetail(d.id),
        }, 'Review'))))));
  }

  async function showDetail(id, notice = '') {
    const { dispute, version, firstApproverIsMe, history } = await api('GET', `/api/disputes/${id}`);

    // Hiding a button here is only a convenience. The server checks every action again.
    async function act(action, extra = {}) {
      let message = '';
      try {
        await api('POST', `/api/disputes/${id}/${action}`, { version, ...extra });
      } catch (error) {
        message = error.message;
      }
      await Promise.all([showDetail(id, message), refreshList(), refreshDashboard()]);
    }
    const actionButton = (text, action) => el('button', {
      type: 'button',
      onclick: (event) => { event.target.disabled = true; act(action); },
    }, text);

    const inReview = dispute.status === 'InReview';
    const awaiting = dispute.status === 'AwaitingSecondApproval';
    detail.hidden = false;
    detail.replaceChildren(
      el('h1', {}, `${dispute.merchant}, ${formatMoney(dispute.amountIls)} `, badge(dispute.status)),
      el('p', { className: 'error', role: 'alert' }, notice),
      el('p', {}, `${dispute.customerName} (${dispute.customerEmail}), charged on ${dispute.chargeDate}`),
      el('p', {}, dispute.reason),
      dispute.rejectionReason ? el('p', {}, `Rejected because: ${dispute.rejectionReason}`) : '',
      el('div', { className: 'actions' },
        dispute.status === 'New' ? actionButton('Start review', 'start-review') : null,
        inReview ? actionButton('Approve', 'approve') : null,
        awaiting && !firstApproverIsMe ? actionButton('Give second approval', 'approve') : null,
        awaiting && firstApproverIsMe
          ? el('p', { className: 'muted' }, 'You gave the first approval. A different agent must give the second.') : null),
      inReview || awaiting
        ? form('Reject', [field('Reason for rejecting', 'reason', { rows: 2, maxLength: 2000 })],
          (values) => act('reject', { reason: values.reason }))
        : '',
      el('h2', {}, 'History'),
      history.length === 0
        ? el('p', { className: 'muted' }, 'No status changes yet.')
        : table(['When', 'Agent', 'From', 'To'], history.map((h) => el('tr', {},
          el('td', {}, formatTime(h.changedAt)),
          el('td', {}, h.changedBy),
          el('td', {}, badge(h.oldStatus)),
          el('td', {}, badge(h.newStatus))))));
    detail.scrollIntoView({ block: 'nearest' });
  }

  let timer;
  search.addEventListener('input', () => { clearTimeout(timer); timer = setTimeout(refreshList, 250); });
  status.addEventListener('change', refreshList);

  main.replaceChildren(tiles, detail, el('section', { className: 'card' },
    el('h1', {}, 'Work queue'),
    el('div', { className: 'filters' }, el('label', {}, 'Status', status), el('label', {}, 'Search', search)),
    list));
  await Promise.all([refreshDashboard(), refreshList()]);
}
