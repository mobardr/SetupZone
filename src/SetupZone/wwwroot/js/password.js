document.querySelectorAll(".password-toggle").forEach(button => {
    const input = document.getElementById(button.getAttribute("aria-controls"));
    const field = input.id === "ConfirmPassword" ? "password confirmation" : "password";

    function updateLabel() {
        const action = input.type === "password" ? "Show" : "Hide";
        button.textContent = action;
        button.setAttribute("aria-label", action + " " + field);
    }

    updateLabel();
    button.hidden = false;
    button.addEventListener("click", () => {
        input.type = input.type === "password" ? "text" : "password";
        updateLabel();
    });
});
