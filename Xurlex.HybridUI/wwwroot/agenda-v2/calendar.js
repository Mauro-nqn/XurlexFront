const roots = new WeakMap();
let loading;

function assets() {
    if (loading) return loading;
    const css = document.createElement('link');
    css.rel = 'stylesheet';
    css.href = new URL('./main.min.css', import.meta.url);
    document.head.append(css);

    const script = file => new Promise((resolve, reject) => {
        const node = document.createElement('script');
        node.src = new URL(file, import.meta.url);
        node.onload = resolve;
        node.onerror = () => { node.remove(); reject(new Error('No se pudo cargar FullCalendar')); };
        document.head.append(node);
    });
    loading = (globalThis.FullCalendar ? Promise.resolve() : script('./main.min.js'))
        .then(() => script('./locales-all.min.js'))
        .catch(error => { loading = null; css.remove(); throw error; });
    return loading;
}

const relojArgentina = new Intl.DateTimeFormat('sv-SE', {
    timeZone: 'America/Argentina/Buenos_Aires',
    year: 'numeric', month: '2-digit', day: '2-digit',
    hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23'
});

// El calendario usa UTC como eje civil y .NET convierte el horario real antes de guardar.
function ahoraCivil() {
    const partes = Object.fromEntries(relojArgentina.formatToParts().map(p => [p.type, p.value]));
    return `${partes.year}-${partes.month}-${partes.day}T${partes.hour}:${partes.minute}:${partes.second}Z`;
}

export async function mount(root, callback, initialDate, puedeCrear, preferencias = {}) {
    await assets();
    if (!root.isConnected || roots.has(root)) return;
    let frame = 0;
    let size = "";
    let source;
    const hora = n => String(n).padStart(2, '0') + ':00:00';
    const desde = preferencias.horaDesde ?? 8;
    const hasta = preferencias.horaHasta ?? 19;
    let rango = [desde, hasta];
    const calendar = new FullCalendar.Calendar(root, {
        locale: 'es',
        // Los valores son horas civiles argentinas proyectadas por .NET. UTC evita desplazamientos del SO.
        timeZone: 'UTC',
        initialDate,
        initialView: preferencias.vista ?? 'dayGridMonth',
        weekends: preferencias.finesDeSemana ?? true,
        slotMinTime: hora(desde), slotMaxTime: hora(hasta), scrollTime: hora(desde),
        buttonText: { list: 'Agenda' },
        headerToolbar: { left: 'prev,next today', center: 'title', right: 'dayGridMonth,timeGridWeek,timeGridDay,listWeek' },
        height: '100%', expandRows: true, dayMaxEvents: true, nowIndicator: true, editable: false,
        firstDay: 1,
        now: ahoraCivil,
        eventTimeFormat: { hour: '2-digit', minute: '2-digit', hour12: false },
        slotLabelFormat: { hour: '2-digit', minute: '2-digit', hour12: false },
        eventClassNames: info => info.event.extendedProps.destacarPersonal ? ['agenda-rel-personal'] : [],
        eventDidMount: info => {
            const { detalle } = info.event.extendedProps;
            if (detalle) {
                info.el.title = detalle;
                info.el.setAttribute('aria-label', detalle);
            }
        },
        eventContent: info => {
            const datos = info.event.extendedProps;
            const contenedor = document.createElement('span');
            contenedor.className = 'agenda-fc-evento';
            const titulo = document.createElement('strong');
            const lista = info.view.type.startsWith('list');
            const amplia = lista || info.view.type === 'timeGridDay';
            titulo.className = 'agenda-fc-titulo';
            titulo.textContent = info.event.title;
            const estado = document.createElement('span');
            estado.className = 'agenda-fc-estado';
            estado.style.setProperty('--estado-agenda', datos.colorEstado);
            estado.textContent = datos.estado;
            const encabezado = document.createElement('span');
            encabezado.className = 'agenda-fc-encabezado';
            encabezado.append(titulo);
            if (!lista && info.timeText) {
                const horaEvento = document.createElement('span');
                horaEvento.className = 'agenda-fc-hora';
                horaEvento.textContent = info.timeText;
                encabezado.append(horaEvento);
            }
            encabezado.append(estado);
            contenedor.append(encabezado);

            const identificaciones = document.createElement('span');
            identificaciones.className = 'agenda-fc-identificaciones';
            contenedor.append(identificaciones);
            const agregarIdentificacion = contenido => {
                const grupo = document.createElement('span');
                grupo.className = 'agenda-meta-item';
                grupo.append(contenido);
                identificaciones.append(grupo);
            };
            if (datos.paraMi) {
                const personal = document.createElement('span');
                personal.className = 'agenda-fc-personal';
                const icono = document.createElement('i');
                icono.className = 'bi bi-person-check-fill';
                icono.setAttribute('aria-hidden', 'true');
                personal.append(icono, ' Para mí');
                agregarIdentificacion(personal);
            }
            const visibilidad = document.createElement('span');
            visibilidad.className = 'agenda-fc-visibilidad';
            visibilidad.title = datos.visibilidad;
            if (datos.soloVisibleParaMi) visibilidad.classList.add('agenda-visibilidad-privada');
            const iconoVisibilidad = document.createElement('i');
            iconoVisibilidad.className = 'bi ' + (datos.soloVisibleParaMi ? 'bi-lock-fill' :
                datos.visibilidadGeneral ? 'bi-building' : 'bi-people');
            iconoVisibilidad.setAttribute('aria-hidden', 'true');
            visibilidad.append(iconoVisibilidad, ' ');
            const etiquetaVisibilidad = document.createElement('span');
            if (datos.soloVisibleParaMi && info.view.type === 'dayGridMonth')
                etiquetaVisibilidad.className = 'visually-hidden';
            etiquetaVisibilidad.textContent = datos.visibilidad;
            visibilidad.append(etiquetaVisibilidad);
            agregarIdentificacion(visibilidad);
            if (datos.creadoPorMi) agregarIdentificacion('Creado por mí');
            if (datos.reciboRecordatorio) agregarIdentificacion('Recibo recordatorio');
            if (datos.tipo) agregarIdentificacion(datos.tipo);
            if (amplia) {
                for (const dato of [datos.gestion, datos.participantes].filter(Boolean))
                    agregarIdentificacion(dato);
            }
            if (amplia && preferencias.descripcion !== false && datos.descripcion) {
                const descripcion = document.createElement('span');
                descripcion.className = 'agenda-fc-datos agenda-fc-descripcion';
                descripcion.textContent = datos.descripcion;
                contenedor.append(descripcion);
            }
            return { domNodes: [contenedor] };
        },
        dateClick: info => {
            if (puedeCrear) notify('CrearEnFecha', info.dateStr.slice(0, 10), info.allDay ? '' : info.dateStr.slice(11, 19));
        },
        datesSet: info => notify('CambiarRango', info.startStr.slice(0, 10), info.endStr.slice(0, 10)),
        eventClick: info => notify('AbrirEvento', Number(info.event.id))
    });
    const notify = (name, ...args) => {
        if (roots.has(root)) callback.invokeMethodAsync(name, ...args).catch(() => { });
    };
    const resize = new ResizeObserver(() => {
        const currentSize = `${root.clientWidth}:${root.clientHeight}`;
        if (currentSize === size) return;
        size = currentSize;
        if (!root.clientWidth || !root.clientHeight || frame) return;
        frame = requestAnimationFrame(() => { frame = 0; if (roots.has(root)) calendar.updateSize(); });
    });
    const cleanup = new MutationObserver(() => { if (!root.isConnected) dispose(root); });
    roots.set(root, {
        update(events) {
            const horarios = events.filter(e => !e.allDay && e.start?.includes('T'));
            const inicio = Math.min(desde, ...horarios.map(e => Number(e.start.slice(11, 13))));
            const fin = Math.max(hasta, ...horarios.map(e => !e.end
                ? Number(e.start.slice(11, 13)) + 1
                : e.start.slice(0, 10) !== e.end.slice(0, 10) ? 24 : Number(e.end.slice(11, 13)) + 1));
            calendar.batchRendering(() => {
                if (rango[0] !== inicio || rango[1] !== fin) {
                    rango = [inicio, fin];
                    calendar.setOption('slotMinTime', hora(inicio));
                    calendar.setOption('slotMaxTime', hora(fin));
                }
                source?.remove();
                source = calendar.addEventSource(events);
            });
        },
        close() { resize.disconnect(); cleanup.disconnect(); cancelAnimationFrame(frame); calendar.destroy(); }
    });
    resize.observe(root);
    cleanup.observe(document.body, { childList: true, subtree: true });
    calendar.render();
}

export function update(root, events) { roots.get(root)?.update(events); }

export function dispose(root) {
    const entry = roots.get(root);
    if (!entry) return;
    roots.delete(root);
    entry.close();
}

