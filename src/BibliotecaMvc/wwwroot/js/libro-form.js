// Reglas de Stock y Precio
window.initLibroForm = function (form) {
    const $form = $(form);
    const $stock = $form.find('#Stock');
    const $minimo = $form.find('#StockMinimo');

    const limite = () => {
        const valor = parseInt($minimo.val(), 10);
        return Number.isNaN(valor) ? Number($stock.data('stock-minimo')) : valor;
    };

    
    const esStockValido = value => /^\d+$/.test(String(value ?? '').trim());

    $.validator.addMethod('stockvalido', esStockValido,
        'El stock no debe ser menor que 0.');

    $stock.rules('add', { required: true, stockvalido: true });

    // Aviso de stock bajo
    $minimo.rules('add', { required: true, stockvalido: true });
    const avisarStockBajo = () => {
        const valor = String($stock.val() ?? '');
        const bajo = esStockValido(valor) && Number(valor) <= limite();
        $form.find('#stockAviso').prop('hidden', !bajo);
    };
    $stock.on('input', avisarStockBajo);
    avisarStockBajo();

    const $precio = $form.find('#Precio');
    const $maximo = $form.find('#PrecioMaximo'); 
    const vigente = $precio.attr('max');

    const precioMaximo = () => {
        const valor = Number($maximo.val());
        return valor >= 0.01 && valor <= 100000 ? valor.toFixed(2) : vigente;
    };

    $precio.rules('add', { messages: { max: () => `El precio máximo permitido es $${precioMaximo()}.` } });

    $maximo.on('input', () => {
        const tope = precioMaximo();
        $precio.attr('max', tope);
        $form.find('#precioMaximoTexto').text(tope);
        if ($precio.val()) $precio.valid();
    });

    $minimo.on('input', avisarStockBajo);
};

$(function () {
    const form = document.querySelector('main #formLibro');
    if (form) window.initLibroForm(form);
});