// Formularios de crear/editar en <dialog>. La sesión viaja en la cookie JWT HttpOnly
// (same-origin) y el token antiforgery va dentro del FormData.
(function () {
    var modal = document.getElementById('formModal');
    if (!modal) return;
    var cuerpo = modal.querySelector('.modal-cuerpo');
    var origen = null, turno = 0, modificado = false, pulsadoFuera = false;

    function pedir(url, opciones) {
        return fetch(url, Object.assign({
            credentials: 'same-origin', cache: 'no-store',
            headers: { 'X-Requested-With': 'fetch', Accept: 'application/json' }
        }, opciones));
    }

    function mostrarError(mensaje) {
        var alerta = cuerpo.querySelector('.modal-error');
        if (!alerta) {
            alerta = document.createElement('div');
            alerta.className = 'alert alert-danger modal-error';
            alerta.setAttribute('role', 'alert');
            var titulo = cuerpo.querySelector('#formModalTitle');
            if (titulo) titulo.after(alerta); else cuerpo.prepend(alerta);
        }
        alerta.textContent = mensaje;
        alerta.scrollIntoView({ block: 'nearest' });
    }

    async function mensajeDe(res) {
        if (res.status === 401) return 'Tu sesión expiró. Vuelve a iniciar sesión.';
        if (res.status === 403) return 'No tienes permisos para esta acción.';
        if (res.status === 404) return 'El registro ya no existe.';
        if (res.status === 423) {
            var p = await res.json().catch(function () { return {}; });
            return p.mensaje || 'El módulo está fuera de horario.';
        }
        return 'No se pudo completar la operación. Recarga la página e inténtalo de nuevo.';
    }

    function estado(texto) {
        cuerpo.innerHTML = '<h2 class="modal-title" id="formModalTitle"></h2>';
        cuerpo.firstChild.textContent = texto;
    }

    function preparar(html) {
        cuerpo.innerHTML = html;
        var form = cuerpo.querySelector('form');
        var $ = window.jQuery;
        if ($ && $.validator && $.validator.unobtrusive) $.validator.unobtrusive.parse(form);
        if (form.id === 'formLibro') window.initLibroForm(form);
        if (form.id === 'formPerfil') window.initPerfilForm(form, mostrarError);
        form.addEventListener('submit', enviar);
        var campo = form.querySelector('.input-validation-error') ||
            form.querySelector('input:not([type=hidden]):not([type=file]):not([type=radio]), select, textarea');
        if (campo) campo.focus();
    }

    async function abrir(url) {
        var actual = ++turno;
        modificado = false;
        estado('Cargando…');
        if (!modal.open) modal.showModal();
        try {
            var res = await pedir(url);
            var texto = res.ok ? await res.text() : await mensajeDe(res);
            if (actual !== turno) return;
            if (res.ok && !res.redirected) preparar(texto);
            else { estado('No se pudo abrir'); mostrarError(res.ok ? 'Recarga la página e inténtalo de nuevo.' : texto); }
        } catch (e) {
            if (actual === turno) { estado('No se pudo abrir'); mostrarError('No hay conexión con el servidor.'); }
        }
    }

    async function enviar(ev) {
        ev.preventDefault();
        var form = ev.currentTarget;
        var $ = window.jQuery;
        if (form.dataset.enviando || ($ && $.fn.valid && !$(form).valid())) return;

        var actual = turno;
        var boton = form.querySelector('[type=submit]');
        form.dataset.enviando = '1';
        boton.disabled = true;
        try {
            var res = await pedir(form.getAttribute('action'), { method: 'POST', body: new FormData(form) });
            // Guardado: recargar conserva filtros y página, y muestra el toast de TempData.
            if (res.ok && !res.redirected) { location.reload(); return; }
            if (actual !== turno) return;
            if (res.status === 400) {
                var html = await res.text();
                // Un 400 sin formulario es un rechazo antiforgery o de la petición.
                var doc = new DOMParser().parseFromString(html, 'text/html');
                if (doc.querySelector('#formModalTitle')) { preparar(html); return; }
            }
            mostrarError(await mensajeDe(res));
        } catch (e) {
            mostrarError('No hay conexión con el servidor.');
        }
        delete form.dataset.enviando;
        boton.disabled = false;
    }

    document.addEventListener('click', function (ev) {
        var enlace = ev.target.closest('a[data-modal-form]');
        if (!enlace || ev.button !== 0 || ev.ctrlKey || ev.metaKey || ev.shiftKey || ev.altKey) return;
        ev.preventDefault();
        var menu = enlace.closest('details.menu');
        origen = menu ? menu.querySelector('summary') : enlace;
        if (menu) menu.open = false;
        abrir(enlace.href);
    });

    // Clic fuera: solo cierra si no hay cambios, para no perder lo escrito.
    modal.addEventListener('input', function () { modificado = true; });
    modal.addEventListener('change', function () { modificado = true; });
    modal.addEventListener('mousedown', function (ev) { pulsadoFuera = ev.target === modal; });
    modal.addEventListener('click', function (ev) {
        if (ev.target === modal && pulsadoFuera && !modificado) modal.close();
    });

    // Cubre ESC, botones y clic fuera.
    modal.addEventListener('close', function () {
        turno++;
        cuerpo.innerHTML = '';
        if (origen) origen.focus();
    });
})();
