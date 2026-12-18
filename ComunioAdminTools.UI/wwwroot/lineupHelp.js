export function open(dialog) {
    if (!dialog.open) {
        dialog.showModal();
        dialog.scrollTop = 0;
    }
}
