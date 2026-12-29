// Filtering and sorting still work through the GET form without JavaScript.
const filters = document.querySelector(".filters");
const smallScreen = window.matchMedia("(max-width: 800px)");

function setFilterVisibility() {
    filters.open = !smallScreen.matches || document.querySelector(".validation-summary-errors") !== null;
}

setFilterVisibility();
smallScreen.addEventListener("change", setFilterVisibility);
document.querySelector("#Sort").addEventListener("change", event => {
    event.target.form.requestSubmit();
});
