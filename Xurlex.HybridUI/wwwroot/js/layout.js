window.cerrarMobileMenu = () => {
        const el = document.getElementById('mobileMenu');
        if (!el || !window.bootstrap) return;

        const offcanvas = bootstrap.Offcanvas.getInstance(el) || new bootstrap.Offcanvas(el);
        offcanvas.hide();
    }



    window.obtenerAnchoPantalla = () => window.innerWidth;