/*!
 * jquery.bluechilli.filter-cookie.js 1.0
 * Provides filter value persistence using cookies, scoped by pageId.
 * Usage: var filters = $('#filters').filterCookie({ pageId: 'UserList' }); filters.loadFilters();
 * Selects whose selected option starts with "Any " (or with no value) and unchecked checkboxes count as defaults
 * and are not saved; saved values are only applied to fields still at their default.
 */
(function ($) {
    $.fn.filterCookie = function (options) {
        // options: { pageId: string }
        var settings = $.extend({
            pageId: null // required
        }, options);

        if (!settings.pageId) {
            throw new Error("filterCookie: pageId is required.");
        }

        var cookieName = "FilterCookie_" + settings.pageId;

        function isDefaultSelect($el) {
            var text = $el.find("option:selected").text() || "";
            if (text != "" && text.startsWith("Any ")) return true;

            var val = $el.val();
            if (Array.isArray(val)) {
                return val.length === 0 || (val.length === 1 && (val[0] === "" || val[0] == null));
            }
            return val == null || (typeof val === "string" && val.trim() === "");
        }

        function isDefaultCheckbox($el) {
            return !$el.prop('checked');
        }

        function readCookie() {
            var name = cookieName + "=";
            var ca = document.cookie.split(';');
            for (var i = 0; i < ca.length; i++) {
                var c = ca[i].trim();
                if (c.indexOf(name) === 0) {
                    // Decode only this cookie's value: another cookie with a stray % would make decoding the whole string throw.
                    try {
                        return JSON.parse(decodeURIComponent(c.substring(name.length)));
                    } catch (e) {
                        return null;
                    }
                }
            }
            return null;
        }

        // Save current filter values to cookie
        this.saveFilters = function () {
            var values = {};
            // Save select values
            this.find('select').each(function () {
                var $el = $(this);
                var id = $el.attr('id');
                if (id && !isDefaultSelect($el)) {
                    values[id] = $el.val();
                }
            });

            // Save checkbox states
            this.find('input[type="checkbox"]').each(function () {
                var $el = $(this);
                var id = $el.attr('id');
                if (id && !isDefaultCheckbox($el)) {
                    values[id] = $el.prop('checked');
                }
            });
            var expires = new Date();
            expires.setDate(expires.getDate() + 30);
            document.cookie = cookieName + "=" + encodeURIComponent(JSON.stringify(values)) +
                ";expires=" + expires.toUTCString() + ";path=/;SameSite=Lax";
        }.bind(this);

        // Load filter values from cookie and set them
        this.loadFilters = function () {
            var values = readCookie();
            if (!values) return;
            // Load select values
            this.find('select').each(function () {
                var $el = $(this);
                var id = $el.attr('id');
                if (id && values[id] !== undefined && isDefaultSelect($el)) {
                    $el.val(values[id]);
                }
            });
            // Load checkbox states
            this.find('input[type="checkbox"]').each(function () {
                var $el = $(this);
                var id = $el.attr('id');
                if (id && values[id] !== undefined && isDefaultCheckbox($el)) {
                    $el.prop('checked', !!values[id]);
                }
            });
        }.bind(this);

        // Attach change event to save filters automatically
        this.on('change', 'select,input[type="checkbox"]', this.saveFilters);

        // Return jQuery object for chaining
        return this;
    };
})(jQuery);
