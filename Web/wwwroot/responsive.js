// Phone layout helper. Below 621px style.css shows each table row as a card; this copies each
// column header onto its cells (data-label) so the card can say what every value is.
(function () {
  function labelTables() {
    document.querySelectorAll('.table-container table').forEach(table => {
      const heads = Array.from(table.querySelectorAll('thead th'), th => th.textContent.trim());
      if (!heads.length) return;
      table.querySelectorAll('tbody tr').forEach(row => {
        Array.from(row.children).forEach((cell, i) => {
          if (cell.tagName !== 'TD' || cell.colSpan > 1 || !heads[i]) return;
          if (cell.getAttribute('data-label') !== heads[i]) cell.setAttribute('data-label', heads[i]);
        });
      });
    });
  }

  let queued = false;
  function schedule() {
    if (queued) return;
    queued = true;
    requestAnimationFrame(() => { queued = false; labelTables(); });
  }

  const main = document.querySelector('.main');
  if (!main) return;
  // Only child nodes are observed; setting data-label is an attribute change, so this cannot loop.
  new MutationObserver(schedule).observe(main, { childList: true, subtree: true });
  labelTables();
})();
