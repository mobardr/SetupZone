const paymentForm = document.getElementById("payment-form");
const confirmButton = paymentForm.querySelector("button[type=submit]");
const quantities = [...document.querySelectorAll(".buy-quantity input[type=number]")];

function checkQuantities() {
    const pending = quantities.some(input => input.value !== input.defaultValue);
    document.getElementById("quantity-reminder").hidden = !pending;
    confirmButton.disabled = pending;
}

quantities.forEach(input => input.addEventListener("input", checkQuantities));
window.addEventListener("pageshow", () => {
    confirmButton.textContent = "Confirm Payment";
    paymentForm.removeAttribute("aria-busy");
    checkQuantities();
});
paymentForm.addEventListener("submit", () => {
    confirmButton.disabled = true;
    confirmButton.textContent = "Processing…";
    paymentForm.setAttribute("aria-busy", "true");
});
