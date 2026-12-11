// Pone en la página la última versión publicada. Si no se puede consultar, se queda la que está escrita.
(function () {
  var ultima = "https://api.github.com/repos/SX110903/facesdk/releases/latest";

  fetch(ultima, { headers: { Accept: "application/vnd.github+json" } })
    .then(function (respuesta) {
      return respuesta.ok ? respuesta.json() : Promise.reject(respuesta.status);
    })
    .then(function (release) {
      var version = (release.tag_name || "").replace(/^v/, "");
      if (!version) {
        return;
      }

      var fecha = new Date(release.published_at).toLocaleDateString("es-ES", {
        day: "numeric",
        month: "long",
        year: "numeric",
      });
      var instalador = (release.assets || []).filter(function (archivo) {
        return archivo.name === "Tai-win-Setup.exe";
      })[0];

      escribir("[data-version]", version);
      escribir("[data-fecha]", fecha);
      if (instalador) {
        escribir("[data-tamano]", Math.round(instalador.size / 1e6) + " MB");
      }

      var enlace = document.querySelector("[data-release-link]");
      if (enlace && release.html_url) {
        enlace.href = release.html_url;
      }

      mostrarHuella(release.body || "");
    })
    .catch(function () {
      // Sin red o con el límite de consultas agotado: la página ya trae una versión válida.
    });

  // Las notas de la release llevan las sumas SHA-256 y, si se ha analizado, el enlace a VirusTotal.
  function mostrarHuella(notas) {
    var huella = /([0-9a-f]{64})\s+Tai-win-Setup\.exe/.exec(notas);
    if (!huella) {
      return;
    }

    escribir("[data-sha]", huella[1]);
    var analisis = "https://www.virustotal.com/gui/file/" + huella[1];
    if (notas.indexOf(analisis) !== -1) {
      document.querySelector("[data-virustotal]").href = analisis;
      document.querySelector("[data-virustotal-item]").hidden = false;
    }
  }

  function escribir(selector, texto) {
    document.querySelectorAll(selector).forEach(function (nodo) {
      nodo.textContent = texto;
    });
  }
})();
