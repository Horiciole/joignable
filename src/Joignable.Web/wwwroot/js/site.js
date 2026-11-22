// Joignable : JavaScript minimal (budget total < 20 Ko compressés).
// Chaque page doit rester utilisable sans JavaScript ; ce fichier n’apporte que du confort.
"use strict";

// Page d’attente d’une vérification WhatsApp : interroge l’état toutes les 3 secondes (au plus
// 30 minutes) et envoie le formulaire dès que le message est reçu. Sans JavaScript, le bouton
// « J’ai envoyé le message » fait la même chose.
(function () {
  const form = document.querySelector("form[data-poll]");
  if (!form || !window.fetch) {
    return;
  }

  const url = form.getAttribute("data-poll");
  const status = form.querySelector("[data-poll-status]");
  const deadline = Date.now() + 30 * 60 * 1000;
  let stopped = false;

  async function poll() {
    if (stopped || Date.now() > deadline) {
      return;
    }

    try {
      const response = await fetch(url, { headers: { Accept: "application/json" }, credentials: "same-origin", cache: "no-store" });
      if (response.ok) {
        const data = await response.json();
        if (data.status === "verified" || data.status === "ended") {
          stopped = true;
          if (status && data.status === "verified") {
            status.textContent = "Message reçu, connexion…";
          }
          form.submit();
          return;
        }
      }
    } catch {
      // Réseau instable : on réessaie au tour suivant.
    }

    window.setTimeout(poll, 3000);
  }

  if (status) {
    status.textContent = "En attente de votre message WhatsApp…";
  }
  window.setTimeout(poll, 3000);
})();
