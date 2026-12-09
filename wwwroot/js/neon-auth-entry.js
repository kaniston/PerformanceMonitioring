import { createAuthClient } from "@neon/neon-js/auth";

const auth = createAuthClient(`${window.location.origin}/neon-auth`);
const form = document.getElementById("neon-auth-form");
const toggle = document.getElementById("auth-toggle");
const nameGroup = document.getElementById("auth-name-group");
const nameInput = document.getElementById("auth-name");
const passwordInput = document.getElementById("auth-password");
const submitButton = document.getElementById("auth-submit");
const errorMessage = document.getElementById("auth-error");

if (form) {
    toggle.addEventListener("click", () => {
        const signingUp = form.dataset.mode !== "signup";
        form.dataset.mode = signingUp ? "signup" : "signin";
        nameGroup.classList.toggle("d-none", !signingUp);
        nameInput.required = signingUp;
        passwordInput.autocomplete = signingUp ? "new-password" : "current-password";
        submitButton.textContent = signingUp ? "Create account" : "Sign in";
        toggle.textContent = signingUp ? "Back to sign in" : "Create an account";
        errorMessage.hidden = true;
    });

    form.addEventListener("submit", async (event) => {
        event.preventDefault();
        errorMessage.hidden = true;
        submitButton.disabled = true;

        const formData = new FormData(form);
        try {
            if (form.dataset.mode === "signup") {
                await auth.signUp.email({
                    email: formData.get("email"),
                    password: formData.get("password"),
                    name: formData.get("name")
                });
            } else {
                await auth.signIn.email({
                    email: formData.get("email"),
                    password: formData.get("password")
                });
            }

            const requestedReturnUrl = window.neonLoginReturnUrl;
            const returnUrl = typeof requestedReturnUrl === "string" &&
                requestedReturnUrl.startsWith("/") &&
                !requestedReturnUrl.startsWith("//")
                ? requestedReturnUrl
                : "/";
            window.location.assign(returnUrl);
        } catch (error) {
            errorMessage.textContent = error instanceof Error
                ? error.message
                : "Authentication failed. Please try again.";
            errorMessage.hidden = false;
        } finally {
            submitButton.disabled = false;
        }
    });
}

const signOutButton = document.getElementById("neon-signout");
if (signOutButton) {
    signOutButton.addEventListener("click", async () => {
        signOutButton.disabled = true;
        try {
            await auth.signOut();
            window.location.assign("/Account/Login");
        } catch (error) {
            signOutButton.disabled = false;
            window.alert(error instanceof Error ? error.message : "Sign out failed.");
        }
    });
}
