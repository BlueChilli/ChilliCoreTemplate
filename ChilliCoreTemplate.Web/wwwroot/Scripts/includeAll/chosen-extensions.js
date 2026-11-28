(function ($) {
    $.fn.addNewEntries = function () {
        return this.each(function () {
            var $select = $(this);
            var $chosenContainer = $select.next('.chosen-container');

            $chosenContainer.off('keyup.addNewEntries').on('keyup.addNewEntries', function (event) {
                if (event.which !== 13) {
                    return;
                }

                var value = $(event.target).val();
                if (value === '') {
                    return;
                }

                $select.append($('<option />', { value: value, text: value, selected: 'selected' }));
                $select.trigger('chosen:updated');
            });
        });
    };
})(jQuery);
