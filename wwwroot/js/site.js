// AcxiomCRM client helpers

// "notinpast" client rule paired with the server NotInPastAttribute.
// Opportunity forms: skipped when the #Stage select is Won or Lost (closed deals may have past dates).
if (window.jQuery && $.validator && $.validator.unobtrusive) {
    $.validator.addMethod('notinpast', function (value, element) {
        if (!value) return true;
        var stage = document.getElementById('Stage');
        if (stage && (stage.value === 'Won' || stage.value === 'Lost')) return true;
        var parts = value.split('-');
        var d = parts.length === 3 ? new Date(+parts[0], +parts[1] - 1, +parts[2]) : new Date(value);
        var t = new Date(); t.setHours(0, 0, 0, 0);
        return d >= t;
    });
    $.validator.unobtrusive.adapters.addBool('notinpast');
}

// Shared delete confirmation modal: <button data-delete-url="/Customers/Delete/5" data-delete-name="Ravi">
document.addEventListener('click', function (e) {
    var btn = e.target.closest('[data-delete-url]');
    if (!btn) return;
    e.preventDefault();
    var modalEl = document.getElementById('confirmDeleteModal');
    document.getElementById('confirmDeleteForm').setAttribute('action', btn.getAttribute('data-delete-url'));
    document.getElementById('confirmDeleteName').textContent = btn.getAttribute('data-delete-name') || 'this record';
    bootstrap.Modal.getOrCreateInstance(modalEl).show();
});

// Simple confirm for small POST actions: <form data-confirm="Mark as missed?">
document.addEventListener('submit', function (e) {
    var msg = e.target.getAttribute('data-confirm');
    if (msg && !window.confirm(msg)) e.preventDefault();
});

// Tooltips for icon-only action buttons (title attribute).
document.addEventListener('DOMContentLoaded', function () {
    if (!window.bootstrap) return;
    document.querySelectorAll('.actions-cell [title], [data-bs-toggle="tooltip"]').forEach(function (el) {
        bootstrap.Tooltip.getOrCreateInstance(el, { trigger: 'hover focus' });
    });
});
