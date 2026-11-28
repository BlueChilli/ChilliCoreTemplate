//Add your custom javascript that you wanted added to all pages here
function initTooltips() {
    var tooltipTriggerList = [].slice.call(document.querySelectorAll('[data-bs-toggle="tooltip"]'))
    tooltipTriggerList.map(function (tooltipTriggerEl) {
        if (bootstrap.Tooltip.getInstance(tooltipTriggerEl)) return;
        tooltipTriggerEl.addEventListener("click", function () { bootstrap.Tooltip.getInstance(this).hide(); });
        return new bootstrap.Tooltip(tooltipTriggerEl, { trigger: "hover" })
    })

    var popoverTriggerList = [].slice.call(document.querySelectorAll('[data-bs-toggle="popover"]'))
    popoverTriggerList.map(function (popoverTriggerEl) {
        return bootstrap.Popover.getInstance(popoverTriggerEl) || new bootstrap.Popover(popoverTriggerEl)
    })
};

// DataTables builds responsive child rows on expand, after the page initialised its tooltips.
// That event does not bubble, so attach the listener to each table as it initialises.
$(document).on('init.dt', function (e) {
    $(e.target).on('responsive-display.dt', function () {
        initTooltips();
    });
});

function shorten(text, max = 25, to = 20, postfix = '&centerdot;&centerdot;&centerdot;') {
    if (text == null) return '';
    return text.length > max ? '<span data-bs-toggle="tooltip" data-bs-original-title="{0}">{1}</span>'.format(text, text.substr(0, to) + postfix) : text;
}

// Shows a dismissible page message for an action that finished without a reload, matching Templates/PageMessage.
// container: where to show it, for an action started from an offcanvas that stays open over the page.
function pageMessage(message, messageClass = 'success', container = '#page-container') {
    var alert = $('<div class="alert alert-dismissible fade show mb-6 js-page-message"></div>').addClass('alert-' + messageClass).text(message)
        .append('<button aria-hidden="true" data-bs-dismiss="alert" class="btn-close" type="button"></button>');
    $(container).prepend(alert);
    alert[0].scrollIntoView({ behavior: 'smooth', block: 'center' });
    window.setTimeout(function () {
        alert.fadeTo(400, 0).slideUp(400, function () { $(this).remove(); });
    }, 4000);
}

// Show/hide the element a link points at: <a href="#section" class="js-collapse"><i class="bi bi-plus"></i></a>
// $('.js-collapse').on('click', collapse); toggles the target's hide class and the link's first icon (bi-plus/bi-dash).
function collapse(e) {
    e.preventDefault();
    var target = $(this.hash);
    var control = $(this);
    collapseinternal(target, control);
}

function collapseinternal(target, control) {
    if (target.hasClass('hide')) {
        target.removeClass('hide');
        control.children('i:first').removeClass('bi-plus').addClass('bi-dash');
    } else {
        target.addClass('hide');
        control.children('i:first').removeClass('bi-dash').addClass('bi-plus');
    }
}

// collapsestate('#section', 'open' | 'close') sets a js-collapse section's state from code.
function collapsestate(hash, state) {
    var target = $(hash);
    var isHidden = target.hasClass('hide');

    if ((isHidden && state == 'open') || (!isHidden && state == 'close')) {
        var control = $('a.js-collapse[href="{0}"]'.format(hash));
        collapseinternal(target, control);
    }
}
