// Vista "Editar perfil"
window.initPerfilForm = function (form, avisar) {
    avisar = avisar || function (m) { window.showToast('warning', m); };
    if (!form) return;

    var archivo = document.getElementById('Archivo');
    var radios = form.querySelectorAll('input[name="Preset"]');
    var avatar = document.querySelector('#vistaPrevia [data-avatar]');
    var original = { clase: avatar.className, nodos: Array.from(avatar.childNodes) };
    var radioOriginal = form.querySelector('input[name="Preset"]:checked');
    var urlTemporal = null;

    function pintar(clase, nodos) {
        avatar.className = clase;
        avatar.replaceChildren.apply(avatar, nodos);
    }

    function restaurar() {
        archivo.value = '';
        if (radioOriginal) radioOriginal.checked = true;
        pintar(original.clase, original.nodos);
    }

    radios.forEach(function (r) {
        r.addEventListener('change', function () {
            archivo.value = '';
            var copia = r.nextElementSibling.cloneNode(true);
            pintar(copia.className, Array.from(copia.childNodes));
        });
    });

    archivo.addEventListener('change', function () {
        var f = archivo.files[0];
        if (!f) { restaurar(); return; }

        if (f.size > Number(archivo.dataset.max) || !archivo.accept.split(',').includes(f.type)) {
            restaurar();
            avisar('Elige una imagen JPG, PNG o WEBP de 1 MB como máximo.');
            return;
        }

        radios.forEach(function (r) { r.checked = false; });
        if (urlTemporal) URL.revokeObjectURL(urlTemporal);
        urlTemporal = URL.createObjectURL(f);
        var img = document.createElement('img');
        img.alt = 'Vista previa';
        img.src = urlTemporal;
        pintar('avatar avatar-foto', [img]);
    });
};

(function () {
    var form = document.getElementById('formPerfil');
    if (form) window.initPerfilForm(form);
})();
