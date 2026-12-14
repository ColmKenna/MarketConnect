const form = document.getElementById("registration-preview");
const fullName = document.getElementById("Input_FullName");
const profileName = document.getElementById("Input_ProfileName");
const profileNameEdited = document.getElementById("Input_ProfileNameEdited");
const submit = form.querySelector('button[type="submit"]');

fullName.addEventListener("input", () => {
    if (profileNameEdited.value.toLowerCase() !== "true") {
        profileName.value = fullName.value.trim().split(/\s+/, 1)[0];
    }
});

profileName.addEventListener("input", () => {
    profileNameEdited.value = "true";
});

form.addEventListener("submit", (event) => {
    if (submit.getAttribute("aria-disabled") === "true") {
        event.preventDefault();
        return;
    }

    submit.setAttribute("aria-disabled", "true");
});

window.addEventListener("pageshow", () => {
    submit.removeAttribute("aria-disabled");
});
