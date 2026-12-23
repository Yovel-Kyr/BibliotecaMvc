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
    $('#Precio').rules('add', { messages: { max: 'El precio máximo permitido es $10.00.' } });

    $minimo.on('input', () => $stock.valid());
});