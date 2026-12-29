const dialog = document.getElementById("confirm-dialog");
let pendingForm;

// Reuse the column headings as labels on narrow screens.
document.querySelectorAll(".admin-table").forEach(table => {
    const headings = table.tHead.rows[0].cells;
    for (const row of table.tBodies[0].rows) {
        for (const cell of row.cells) {
            cell.dataset.label = headings[cell.cellIndex].textContent;
        }
    }
    table.classList.add("stackable");
});

document.querySelectorAll("form[data-confirm]").forEach(form => {
    form.addEventListener("submit", event => {
        event.preventDefault();
        pendingForm = form;
        document.getElementById("confirm-message").textContent = form.dataset.confirm;
        dialog.returnValue = "";
        dialog.showModal();
    });
});

dialog.addEventListener("close", () => {
    if (dialog.returnValue === "confirm") pendingForm.submit();
    pendingForm = null;
});
