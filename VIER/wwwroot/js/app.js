// Buttons with data-confirm ask yes/no first (e.g. Deactivate)
$(document).on('click', '[data-confirm]', e => {
    if (!confirm($(e.currentTarget).data('confirm'))) {
        e.preventDefault();
    }
});

// Close button
$(document).on('click', '.alert-close', e => {
    $(e.currentTarget).closest('.alert').fadeOut(150);
});
