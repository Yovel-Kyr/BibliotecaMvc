$(function () {
    const $stock = $('#Stock');
    const $minimo = $('#StockMinimo');

    const limite = () => {
        const valor = parseInt($minimo.val(), 10);
        return Number.isNaN(valor) ? Number($stock.data('stock-minimo')) : valor;
    };

    $.validator.addMethod('maxstockminimo',
        value => value === '' || Number(value) <= limite(),
        () => `El stock no puede superar el stock mínimo ${limite()}.`);

    $stock.rules('add', { maxstockminimo: true });
    const $precio = $('#Precio');
    const $maximo = $('#PrecioMaximo'); // solo existe para Admin
    const vigente = $precio.attr('max');

    const precioMaximo = () => {
        const valor = Number($maximo.val());
        return valor >= 0.01 && valor <= 100000 ? valor.toFixed(2) : vigente;
    };

    $precio.rules('add', { messages: { max: () => `El precio máximo permitido es $${precioMaximo()}.` } });

    $maximo.on('input', () => {
        const tope = precioMaximo();
        $precio.attr('max', tope);
        $('#precioMaximoTexto').text(tope);
        if ($precio.val()) $precio.valid();
    });

    $minimo.on('input', () => $stock.valid());
});