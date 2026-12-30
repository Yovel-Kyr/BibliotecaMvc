// Cliente HTTP
(function () {
    class ApiError extends Error {
        constructor(mensaje, status, problema) {
            super(mensaje);
            this.status = status;
            this.problema = problema;
        }
    }

    function avisarBloqueo(p) {
        var id = 'aviso-bloqueo-' + p.clave;
        var aviso = document.getElementById(id);
        if (!aviso) {
            aviso = document.createElement('div');
            aviso.id = id;
            aviso.className = 'alert alert-warning';
            aviso.setAttribute('role', 'alert');
            document.querySelector('main').prepend(aviso);
        }
        aviso.textContent = p.mensaje + ' (Hora actual: ' + p.horaActual + ', ' + p.zonaHoraria + ')';
        window.showToast('warning', p.mensaje);
    }

    function mensajeDe(status, p) {
        if (p && p.errors) return Object.values(p.errors).flat().join(' ');
        if (status === 401) return 'Tu sesión expiró. Vuelve a iniciar sesión.';
        if (status === 403) return 'No tienes permisos para esta acción.';
        return (p && (p.detail || p.title)) || 'No se pudo completar la operación.';
    }

    window.apiFetch = async function (url, opciones) {
        opciones = Object.assign({ credentials: 'same-origin' }, opciones);
        opciones.headers = Object.assign({ Accept: 'application/json', 'X-Requested-With': 'fetch' }, opciones.headers);

        var res;
        try { res = await fetch(url, opciones); }
        catch (e) { throw new ApiError('No hay conexión con el servidor.', 0); }

        var cuerpo = res.status === 204 ? null : await res.json().catch(function () { return null; });
        if (res.ok) return cuerpo;

        if (res.status === 423 && cuerpo) {
            avisarBloqueo(cuerpo);
            throw new ApiError(cuerpo.mensaje, 423, cuerpo);
        }
        throw new ApiError(mensajeDe(res.status, cuerpo), res.status, cuerpo);
    };
})();
