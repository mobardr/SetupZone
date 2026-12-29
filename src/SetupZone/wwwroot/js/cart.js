const clearDialog = document.getElementById("clear-dialog");
document.getElementById("clear-cart").addEventListener("click", () => clearDialog.showModal());
document.getElementById("cancel-clear").addEventListener("click", () => clearDialog.close());
