// Presentation only. Booking and billing rules run in C# on the server.
(() => {
  const sidebar = document.querySelector('#sidebar');
  const toggle = document.querySelector('[data-menu]');
  const scrim = document.querySelector('[data-close-menu]');
  const setMenu = (open) => {
    sidebar?.classList.toggle('mobile-open', open);
    scrim?.classList.toggle('show', open);
    toggle?.setAttribute('aria-expanded', String(open));
  };
  toggle?.addEventListener('click', () => setMenu(toggle.getAttribute('aria-expanded') !== 'true'));
  scrim?.addEventListener('click', () => setMenu(false));
  document.addEventListener('keydown', event => { if (event.key === 'Escape') setMenu(false); });
  document.querySelectorAll('form[data-confirm]').forEach(form => {
    form.addEventListener('submit', event => { if (!window.confirm(form.dataset.confirm)) event.preventDefault(); });
  });
  document.querySelectorAll('[data-print]').forEach(button => button.addEventListener('click', () => window.print()));
})();
