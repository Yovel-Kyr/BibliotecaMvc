(function () {
    var pestanas = document.getElementById('secciones');
    var paneles = document.getElementById('paneles');
    var reloj = document.getElementById('reloj');
    var filtro = document.getElementById('filtroEstado');
    var tarjetas = new Map();
    var secciones = new Map();
    var version = 0;
    var iconos = { Ver: 'eye', Crear: 'plus-lg', Editar: 'pencil-square', Eliminar: 'trash3', Restaurar: 'arrow-counterclockwise' };

    function el(tag, clase, texto) {
        var n = document.createElement(tag);
        if (clase) n.className = clase;
        if (texto) n.textContent = texto;
        return n;
    }

    function crearSeccion(nombre) {
        var primera = !secciones.size;
        var id = 'seccion-' + secciones.size;

        var boton = el('button', 'nav-link' + (primera ? ' active' : ''), nombre);
        boton.type = 'button';
        boton.setAttribute('role', 'tab');
        boton.setAttribute('data-bs-toggle', 'tab');
        boton.setAttribute('data-bs-target', '#' + id);
        var cerradas = el('span', 'badge badge-estado-eliminado ms-2 d-none');
        boton.appendChild(cerradas);
        var item = el('li', 'nav-item');
        item.appendChild(boton);
        pestanas.appendChild(item);

        var panel = el('div', 'tab-pane fade' + (primera ? ' show active' : ''));
        panel.id = id;
        panel.setAttribute('role', 'tabpanel');
        var rejilla = el('div', 'row g-3');
        var vacio = el('p', 'text-muted text-center mt-3 mb-0 d-none', 'Ninguna acción coincide con el filtro.');
        panel.append(rejilla, vacio);
        paneles.appendChild(panel);

        var s = { rejilla: rejilla, cerradas: cerradas, vacio: vacio };
        secciones.set(nombre, s);
        return s;
    }

    function campoHora(etiqueta, descripcion) {
        var input = el('input', 'form-control');
        input.type = 'time';
        input.required = true;
        input.setAttribute('aria-label', descripcion);
        var etiquetado = el('label', 'col-6');
        etiquetado.append(el('span', 'form-label small d-block mb-1', etiqueta), input);
        return { columna: etiquetado, input: input };
    }

    function ajustarHoras(f) {
        f.inicio.disabled = f.fin.disabled = !f.activa.checked;
    }

    function crearTarjeta(m, accion) {
        var f = { col: el('div', 'col-md-6'), sucia: false };
        var desde = campoHora('Desde', 'Hora de inicio de ' + m.nombre);
        var hasta = campoHora('Hasta', 'Hora de fin de ' + m.nombre);
        f.inicio = desde.input;
        f.fin = hasta.input;
        f.estado = el('span');

        var titulo = el('span');
        titulo.append(el('i', 'bi bi-' + (iconos[accion] || 'gear') + ' me-2'), accion);
        var cabecera = el('div', 'card-header d-flex justify-content-between align-items-center');
        cabecera.append(titulo, f.estado);

        f.activa = el('input', 'form-check-input');
        f.activa.type = 'checkbox';
        f.activa.setAttribute('role', 'switch');
        var interruptor = el('label', 'form-check form-switch mb-0');
        interruptor.append(f.activa, el('span', 'form-check-label', 'Limitar horario'));

        f.boton = el('button', 'btn btn-sm btn-primary');
        f.boton.type = 'button';
        f.boton.disabled = true;
        f.boton.append(el('i', 'bi bi-save me-1'), 'Guardar');

        var horas = el('div', 'row g-2 mb-3');
        horas.append(desde.columna, hasta.columna);
        var pie = el('div', 'd-flex justify-content-between align-items-center');
        pie.append(interruptor, f.boton);

        var detalle = el('details', 'mt-3 small text-muted');
        detalle.appendChild(el('summary', '', 'Ver endpoints'));
        m.rutas.forEach(function (r) { detalle.appendChild(el('div', 'isbn', r)); });

        var cuerpo = el('div', 'card-body');
        cuerpo.append(horas, pie, detalle);
        var tarjeta = el('div', 'card h-100');
        tarjeta.append(cabecera, cuerpo);
        f.col.appendChild(tarjeta);

        [f.inicio, f.fin, f.activa].forEach(function (c) {
            c.addEventListener('input', function () {
                f.sucia = true;
                f.boton.disabled = false;
                ajustarHoras(f);
            });
        });
        f.boton.addEventListener('click', function () { guardar(m.id, f); });
        return f;
    }

    function pintar(m, f) {
        f.cerrada = !m.disponible;
        f.limitada = m.restriccionActiva;
        f.estado.className = 'badge ' + (m.disponible ? 'badge-estado-activo' : 'badge-estado-eliminado');
        f.estado.textContent = !m.disponible ? 'Fuera de horario'
            : m.restriccionActiva ? 'Disponible' : 'Disponible (sin horario)';
        if (!f.sucia) {
            f.inicio.value = m.horaInicio;
            f.fin.value = m.horaFin;
            f.activa.checked = m.restriccionActiva;
            ajustarHoras(f);
        }
        reloj.textContent = 'Hora del servidor: ' + m.horaActual + ' (' + m.zonaHoraria + ')';
    }

    function contarCerradas() {
        secciones.forEach(function (s) {
            var total = Array.from(tarjetas.values()).filter(function (f) {
                return f.cerrada && s.rejilla.contains(f.col);
            }).length;
            s.cerradas.textContent = total;
            s.cerradas.title = total + ' fuera de horario';
            s.cerradas.classList.toggle('d-none', !total);
        });
    }

    // ---- Filtro por estado ----
    function coincide(f, valor) {
        switch (valor) {
            case 'disponible': return !f.cerrada;
            case 'fuera': return !!f.cerrada;
            case 'limitado': return !!f.limitada;
            case 'libre': return !f.limitada;
            default: return true;
        }
    }

    function aplicarFiltro() {
        var valor = filtro ? filtro.value : '';
        tarjetas.forEach(function (f) { f.col.classList.toggle('d-none', !coincide(f, valor)); });
        secciones.forEach(function (s) {
            var visibles = Array.from(tarjetas.values()).filter(function (f) {
                return s.rejilla.contains(f.col) && !f.col.classList.contains('d-none');
            }).length;
            s.vacio.classList.toggle('d-none', visibles > 0);
        });
    }

    if (filtro) filtro.addEventListener('change', aplicarFiltro);

    async function cargar() {
        var v = version;
        try {
            var modulos = await apiFetch('/api/disponibilidad', { cache: 'no-store' });
            if (v !== version) return;
            if (!tarjetas.size) paneles.replaceChildren();
            modulos.forEach(function (m) {
                if (!tarjetas.has(m.id)) {
                    var partes = m.nombre.split(' · ');
                    var s = secciones.get(partes[0]) || crearSeccion(partes[0]);
                    tarjetas.set(m.id, crearTarjeta(m, partes[1]));
                    s.rejilla.appendChild(tarjetas.get(m.id).col);
                }
                pintar(m, tarjetas.get(m.id));
            });
            contarCerradas();
            aplicarFiltro();
        } catch (e) {
            showToast('danger', e.message);
        }
    }

    async function guardar(id, f) {
        if (!f.inicio.value || !f.fin.value) {
            showToast('warning', 'Completa la hora de inicio y la hora de fin.');
            return;
        }
        var controles = [f.inicio, f.fin, f.activa, f.boton];
        controles.forEach(function (c) { c.disabled = true; });
        try {
            var m = await apiFetch('/api/disponibilidad/' + id, {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    horaInicio: f.inicio.value.slice(0, 5),
                    horaFin: f.fin.value.slice(0, 5),
                    restriccionActiva: f.activa.checked
                })
            });
            version++;
            f.sucia = false;
            pintar(m, f);
            contarCerradas();
            aplicarFiltro();
            showToast('success', 'Horario de ' + m.nombre + ' guardado.');
        } catch (e) {
            showToast('danger', e.message);
        } finally {
            controles.forEach(function (c) { c.disabled = false; });
            f.boton.disabled = !f.sucia;
            ajustarHoras(f);
        }
    }

    var zona = document.getElementById('zona');
    var guardarZona = document.getElementById('guardarZona');
    var zonaGuardada = '';

    async function cargarZona() {
        try {
            var d = await apiFetch('/api/disponibilidad/zona', { cache: 'no-store' });
            zona.replaceChildren(...d.zonas.map(function (z) { return new Option(z, z); }));
            zona.value = zonaGuardada = d.zonaHoraria;
            zona.disabled = false;
        } catch (e) {
            showToast('danger', e.message);
        }
    }

    zona.addEventListener('change', function () { guardarZona.disabled = zona.value === zonaGuardada; });
    guardarZona.addEventListener('click', async function () {
        var elegida = zona.value;
        zona.disabled = guardarZona.disabled = true;
        try {
            await apiFetch('/api/disponibilidad/zona', {
                method: 'PUT',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ zonaHoraria: elegida })
            });
            zonaGuardada = elegida;
            version++;
            showToast('success', 'Zona horaria guardada.');
            await cargar();
        } catch (e) {
            showToast('danger', e.message);
        } finally {
            zona.disabled = false;
            guardarZona.disabled = zona.value === zonaGuardada;
        }
    });

    cargarZona();
    cargar();
    setInterval(function () { if (!document.hidden) cargar(); }, 10000);
})();