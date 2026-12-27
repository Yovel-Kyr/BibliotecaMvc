// Comportamiento de la interfaz (sustituye a bootstrap.bundle.js).
(function () {
    var raiz = document.documentElement;
    var guardar = function (clave, valor) { try { localStorage.setItem(clave, valor); } catch (e) { } };

    // ---- Modo oscuro ----
    var btnTema = document.getElementById('btnTema');
    var pintarTema = function () { btnTema.setAttribute('aria-checked', String(raiz.classList.contains('dark'))); };
    btnTema.addEventListener('click', function () {
        var oscuro = raiz.classList.toggle('dark');
        guardar('tema', oscuro ? 'dark' : 'light');
        pintarTema();
    });
    pintarTema();

    // ---- Sidebar en móvil ----
    var sidebar = document.getElementById('sidebar');
    var velo = document.getElementById('velo');
    var abrir = document.querySelector('[data-menu-abrir]');
    function menu(visible) {
        sidebar.classList.toggle('abierto', visible);
        velo.classList.toggle('hidden', !visible);
        abrir.setAttribute('aria-expanded', String(visible));
    }
    abrir.addEventListener('click', function () { menu(true); });
    velo.addEventListener('click', function () { menu(false); });

    // ---- Barra lateral contraíble (escritorio) ----
    var btnSidebar = document.getElementById('btnSidebar');
    function pintarSidebar() {
        var mini = raiz.dataset.sidebar === 'mini';
        var texto = mini ? 'Expandir barra lateral' : 'Contraer barra lateral';
        btnSidebar.setAttribute('aria-expanded', String(!mini));
        btnSidebar.setAttribute('aria-label', texto);
        btnSidebar.title = texto;
    }
    btnSidebar.addEventListener('click', function () {
        raiz.dataset.sidebar = raiz.dataset.sidebar === 'mini' ? 'full' : 'mini';
        guardar('sidebar', raiz.dataset.sidebar);
        pintarSidebar();
    });
    pintarSidebar();

    // ---- Avisos (se conservan en este navegador, separados por usuario) ----
    var contenedor = document.getElementById('toastContainer');
    var lista = document.getElementById('avisosLista');
    var contador = document.getElementById('avisosContador');
    var btnTodos = document.getElementById('avisosTodos');
    var claveAvisos = 'avisos:' + hash(document.getElementById('menuAvisos').dataset.usuario || 'anonimo');
    var navegacion = performance.getEntriesByType('navigation')[0];
    var desdeHistorial = !!navegacion && navegacion.type === 'back_forward';
    var avisos = leerAvisos();

    function hash(texto) {
        var h = 5381;
        for (var i = 0; i < texto.length; i++) h = ((h * 33) ^ texto.charCodeAt(i)) >>> 0;
        return h.toString(36);
    }

    function leerAvisos() {
        try {
            var datos = JSON.parse(localStorage.getItem(claveAvisos));
            return Array.isArray(datos) ? datos : [];
        } catch (e) { return []; }
    }

    function pintarContador() {
        var pendientes = avisos.filter(function (a) { return !a.leido; }).length;
        contador.textContent = pendientes;
        contador.classList.toggle('hidden', pendientes === 0);
        btnTodos.disabled = pendientes === 0;
        document.getElementById('avisosVacio').classList.toggle('hidden', avisos.length > 0);
    }

    function pintarEstado(li, leido) {
        var boton = li.querySelector('button');
        var texto = leido ? 'Leída' : 'Marcar como leída';
        li.classList.toggle('leido', leido);
        boton.disabled = leido;
        boton.title = texto;
        boton.setAttribute('aria-label', texto);
    }

    function crearItem(aviso) {
        var li = document.createElement('li');
        li.className = 'aviso';
        li.dataset.id = aviso.id;
        var texto = document.createElement('span');
        texto.className = 'min-w-0 flex-1 break-words';
        texto.textContent = aviso.texto;
        var boton = document.createElement('button');
        boton.type = 'button';
        boton.className = 'aviso-visto';
        boton.innerHTML = '<i class="bi bi-check2"></i>';
        boton.addEventListener('click', function () { marcarLeidos([aviso.id]); });
        li.append(texto, boton);
        pintarEstado(li, aviso.leido);
        return li;
    }

    // Se actualizan los elementos existentes: si se recrearan, el menú se cerraría al pulsar.
    function marcarLeidos(ids) {
        avisos.forEach(function (a) { if (ids.includes(a.id)) a.leido = true; });
        Array.from(lista.children).forEach(function (li) {
            if (ids.includes(li.dataset.id)) pintarEstado(li, true);
        });
        guardar(claveAvisos, JSON.stringify(avisos));
        pintarContador();
    }

    function registrarAviso(mensaje) {
        var id = hash(mensaje);
        var previo = avisos.find(function (a) { return a.id === id; });
        // Volver con "atrás" repite el HTML: no convierte en nuevo lo que ya se leyó.
        if (previo && desdeHistorial) return;

        var aviso = { id: id, texto: mensaje, leido: false };
        avisos = [aviso].concat(avisos.filter(function (a) { return a.id !== id; })).slice(0, 20);
        guardar(claveAvisos, JSON.stringify(avisos));
        lista.replaceChildren.apply(lista, avisos.map(crearItem));
        pintarContador();
    }

    btnTodos.addEventListener('click', function () {
        marcarLeidos(avisos.map(function (a) { return a.id; }));
    });
    lista.replaceChildren.apply(lista, avisos.map(crearItem));
    pintarContador();

    function activarToast(toast, duracion) {
        registrarAviso(toast.querySelector('.toast-body').textContent.trim());
        toast.querySelector('.toast-cerrar').addEventListener('click', function () { toast.remove(); });
        setTimeout(function () { toast.remove(); }, duracion);
    }

    contenedor.querySelectorAll('.toast').forEach(function (t) { activarToast(t, 6000); });

    window.showToast = function (tipo, mensaje) {
        contenedor.querySelectorAll('.toast').forEach(function (t) {
            if (t.querySelector('.toast-body').textContent.trim() === mensaje) t.remove();
        });
        var toast = document.createElement('div');
        toast.className = 'toast toast-' + tipo;
        toast.setAttribute('role', 'alert');
        var cuerpo = document.createElement('span');
        cuerpo.className = 'toast-body';
        cuerpo.textContent = mensaje;
        var cerrar = document.createElement('button');
        cerrar.type = 'button';
        cerrar.className = 'toast-cerrar';
        cerrar.setAttribute('aria-label', 'Cerrar');
        cerrar.innerHTML = '<i class="bi bi-x-lg"></i>';
        toast.append(cuerpo, cerrar);
        contenedor.appendChild(toast);
        activarToast(toast, 5000);
    };

    // ---- Delegación de clics: menús, modales y pestañas ----
    document.addEventListener('click', function (ev) {
        document.querySelectorAll('details.menu[open]').forEach(function (d) {
            if (!d.contains(ev.target)) d.open = false;
        });

        var disparador = ev.target.closest('[data-modal-open]');
        if (disparador && !disparador.disabled) {
            var modal = document.getElementById(disparador.dataset.modalOpen);
            if (modal) {
                modal.dispatchEvent(new CustomEvent('modal:abrir', { detail: disparador }));
                modal.showModal();
            }
        }

        var cerrar = ev.target.closest('[data-modal-close]');
        if (cerrar) cerrar.closest('dialog').close();
        if (ev.target.tagName === 'DIALOG') ev.target.close(); // clic en el fondo

        var pestana = ev.target.closest('[data-bs-toggle="tab"]');
        if (pestana) {
            var panel = document.querySelector(pestana.dataset.bsTarget);
            if (!panel) return;
            pestana.closest('[role="tablist"]').querySelectorAll('[data-bs-toggle="tab"]').forEach(function (b) {
                b.classList.toggle('active', b === pestana);
                b.setAttribute('aria-selected', String(b === pestana));
            });
            Array.from(panel.parentElement.children).forEach(function (p) {
                p.classList.toggle('active', p === panel);
                p.classList.toggle('show', p === panel);
            });
        }
    });

    document.addEventListener('keydown', function (ev) {
        if (ev.key !== 'Escape') return;
        menu(false);
        document.querySelectorAll('details.menu[open]').forEach(function (d) { d.open = false; });
    });

    var delModal = document.getElementById('confirmDeleteModal');
    if (delModal) {
        delModal.addEventListener('modal:abrir', function (ev) {
            delModal.querySelector('#confirmDeleteName').textContent = ev.detail.dataset.name;
            delModal.querySelector('#confirmDeleteForm').setAttribute('action', ev.detail.dataset.deleteUrl);
        });
    }

    // ---- Vista tabla / tarjetas ----
    var botonesVista = document.querySelectorAll('[data-ver]');
    if (!botonesVista.length) return;

    function aplicarVista(vista) {
        var anterior = vista === 'grid' ? '#vistaTabla' : '#vistaGrid';
        var actual = vista === 'grid' ? '#vistaGrid' : '#vistaTabla';
        var marcados = new Set(Array.from(document.querySelectorAll(anterior + ' .chk-fila:checked:not(:disabled)'),
            function (c) { return c.value; }));
        var sincronizar = raiz.dataset.vista !== vista;

        raiz.dataset.vista = vista;
        // Las casillas de la vista oculta se deshabilitan para no enviar ni contar ids repetidos.
        document.querySelectorAll(actual + ' .chk-fila').forEach(function (c) {
            c.disabled = false;
            if (sincronizar) c.checked = marcados.has(c.value);
        });
        document.querySelectorAll(anterior + ' .chk-fila').forEach(function (c) { c.disabled = true; c.checked = false; });
        botonesVista.forEach(function (b) { b.setAttribute('aria-pressed', String(b.dataset.ver === vista)); });
        document.dispatchEvent(new Event('seleccion:actualizar'));
    }

    botonesVista.forEach(function (b) {
        b.addEventListener('click', function () {
            aplicarVista(b.dataset.ver);
            guardar('vista', b.dataset.ver);
        });
    });
    aplicarVista(raiz.dataset.vista);
})();