(function () {
    function formatBytes(bytes) {
        const sizes = ['B', 'KB', 'MB', 'GB'];
        if (bytes === 0) return '0 B';
        const i = Math.floor(Math.log(bytes) / Math.log(1024));
        return (bytes / Math.pow(1024, i)).toFixed(i === 0 ? 0 : 1) + ' ' + sizes[i];
    }

    function createRemoveButton(index) {
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'mfu-remove btn btn-danger btn-xs ms-2';
        btn.dataset.index = index;
        btn.textContent = 'Remove';
        return btn;
    }

    // File names are user data: always set them as text, never as HTML
    function createNameSpan(name, size) {
        const span = document.createElement('span');
        span.textContent = name;
        if (size !== undefined) {
            const sizeSpan = document.createElement('span');
            sizeSpan.className = 'text-secondary';
            sizeSpan.textContent = ` (${formatBytes(size)})`;
            span.appendChild(sizeSpan);
        }
        return span;
    }

    // Helpers to render existing items and manage hidden inputs
    function createExistingListItem(displayText, guid) {
        const li = document.createElement('li');
        li.className = 'd-flex mb-2';
        li.appendChild(createNameSpan(displayText));
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'mfu-remove btn btn-danger btn-xs ms-2';
        btn.dataset.existing = 'true';
        btn.dataset.guid = guid;
        btn.textContent = 'Remove';
        li.appendChild(btn);
        return li;
    }

    function createExistingHiddenInput(baseName, index, guid) {
        const hidden = document.createElement('input');
        hidden.type = 'hidden';
        hidden.name = `${baseName}[${index}].Guid`;
        hidden.value = guid;
        hidden.className = 'mfu-existing-hidden';
        hidden.dataset.guid = guid;
        return hidden;
    }

    // Global registry for adapters to access instance functions without DOM queries
    window.MultipleFileUploadRegistry = window.MultipleFileUploadRegistry || {};

    function init(containerId, options) {
        const container = document.getElementById(containerId);
        if (!container) return;
        const zone = container.querySelector('[data-mfu]');
        const input = container.querySelector('input[type=file]');
        const browse = container.querySelector('.mfu-browse');
        const list = container.querySelector('.mfu-file-list');
        const maxSize = parseInt(zone.dataset.maxSize, 10);
        const isRequired = (options && options.required) || zone.dataset.required === 'true';
        const fieldBaseName = (options && options.fieldBaseName) || 'ExistingFiles';

        // Expose an API for unobtrusive adapter to call without DOM traversal
        let dt = new DataTransfer();
        function currentExistingHiddenInputs() {
            return Array.from(container.querySelectorAll('input.mfu-existing-hidden'));
        }
        function existingItemsCount() {
            return currentExistingHiddenInputs().length;
        }
        // Register instance in global registry
        window.MultipleFileUploadRegistry[containerId] = {
            existingItemsCount: existingItemsCount
        };

        // Tag the input with its container id so the adapter can route to the correct instance
        input.setAttribute('data-mfu-container', containerId);

        // Register unobtrusive adapter (once). Adapter calls our instance function via the registry.
        (function registerMultiFileRequiredAdapter() {
            if (!window.jQuery || !window.jQuery.validator || !window.jQuery.validator.unobtrusive) return;
            const $ = window.jQuery;

            if (!$.validator.methods.multifilerequired) {
                $.validator.addMethod('multifilerequired', function (value, element) {
                    const cid = element.getAttribute('data-mfu-container');
                    const api = window.MultipleFileUploadRegistry && window.MultipleFileUploadRegistry[cid];
                    const hasExisting = api ? api.existingItemsCount() > 0 : false;
                    const hasNew = element.files && element.files.length > 0;
                    return hasExisting || hasNew;
                }, '');

                $.validator.unobtrusive.adapters.add('multifilerequired', [], function (options) {
                    options.rules['multifilerequired'] = true;
                    if (options.message) {
                        options.messages['multifilerequired'] = options.message;
                    }
                });
            }
        })();

        //Add unobtrusive attributes
        input.setAttribute('data-val', 'true');
        input.classList.add('validate');
        if (isRequired) {
            if (!input.getAttribute('data-val-multifilerequired')) {
                input.setAttribute('data-val-multifilerequired', 'Please upload at least one file.');
            }
        }
        if (input.accept) {
            input.setAttribute('data-val-accept', 'File is not one of the supported file types.');
        }

        function refreshList() {
            // Remove only new-file items, preserve existing items in the list
            const items = Array.from(list.children);
            items.forEach(li => {
                const btn = li.querySelector('.mfu-remove');
                const isExisting = btn && btn.dataset.existing === 'true';
                if (!isExisting) {
                    li.remove();
                }
            });

            Array.from(dt.files).forEach((f, i) => {
                const li = document.createElement('li');
                li.className = 'd-flex mb-2';
                li.appendChild(createNameSpan(f.name, f.size));
                li.appendChild(createRemoveButton(i));
                list.appendChild(li);
            });

            input.files = dt.files;
        }

        function validateAndAdd(fileList) {
            let combined = Array.from(dt.files).reduce((a, f) => a + f.size, 0);
            for (const file of fileList) {
                const newTotal = combined + file.size;
                if (maxSize && !Number.isNaN(maxSize) && newTotal > maxSize) {
                    // Do not inject errors here; let server or separate unobtrusive rules handle if needed
                    continue;
                }
                if (input.accept) {
                    const accepted = input.accept.split(',').map(x => x.trim().toLowerCase());
                    const ext = '.' + file.name.split('.').pop().toLowerCase();
                    const type = (file.type || '').toLowerCase();
                    const matches = accepted.some(a => a === ext || (!!type && type === a));
                    if (!matches) {
                        continue;
                    }
                }
                dt.items.add(file);
                combined += file.size;
            }
            refreshList();
        }

        function handleFiles(e, files) {
            e.preventDefault();
            validateAndAdd(files);
        }

        function prepareForBrowse() {
            input.value = '';
        }

        // Initial render of existing files from options
        (function renderExistingFromOptions() {
            if (!options || !Array.isArray(options.existingFiles)) return;
            // Ensure list is empty before adding existing items
            list.innerHTML = '';
            options.existingFiles.forEach((item, index) => {
                const display = item.fileName || item.guid;
                const li = createExistingListItem(display, item.guid);
                list.appendChild(li);
                const hidden = createExistingHiddenInput(fieldBaseName, index, item.guid);
                container.appendChild(hidden);
            });
        })();

        zone.addEventListener('click', () => {
            prepareForBrowse();
            browse.click();
        });

        browse.addEventListener('click', (e) => {
            e.stopPropagation();
            prepareForBrowse();
            input.click();
        });

        input.addEventListener('change', (e) => {
            validateAndAdd(e.target.files);
        });

        zone.addEventListener('dragover', (e) => {
            e.preventDefault();
            zone.classList.add('bg-light');
        });

        zone.addEventListener('dragleave', (e) => {
            e.preventDefault();
            zone.classList.remove('bg-light');
        });

        zone.addEventListener('drop', (e) => {
            handleFiles(e, e.dataTransfer.files);
            zone.classList.remove('bg-light');
        });

        list.addEventListener('click', (e) => {
            const btn = e.target.closest('.mfu-remove');
            if (!btn) return;

            // Existing file removal
            if (btn.dataset.existing === 'true') {
                const guid = btn.dataset.guid;
                const hidden = container.querySelector(`input.mfu-existing-hidden[data-guid="${CSS.escape(guid)}"]`);
                if (hidden) hidden.remove();
                const li = btn.closest('li');
                if (li) li.remove();
                // No inline error UI changes
                return;
            }

            // New file removal
            const index = parseInt(btn.dataset.index, 10);
            const newDt = new DataTransfer();
            Array.from(dt.files).forEach((f, i) => { if (i !== index) newDt.items.add(f); });
            dt = newDt;
            refreshList();
        });

        // initial: no error state; just render
        refreshList();
    }

    window.MultipleFileUploadInit = init;
})();