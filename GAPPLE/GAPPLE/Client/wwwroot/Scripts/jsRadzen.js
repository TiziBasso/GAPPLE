function scrollGrilla(id, scrollEnum) {
    var component = document.getElementById(id);
    var componentOverflow = component.querySelector(".rz-data-grid-data");

    if (scrollEnum == 0)
        componentOverflow.scrollTop = 0;
    else
        componentOverflow.scrollTo(0, componentOverflow.scrollHeight);
}

function scrollDataList(id) {
    var component = document.getElementById(id);
    component.scrollTo(0, component.scrollHeight);
}

function scrollGridToIndex(idGrid, index) {
    setTimeout(function () {
        var grid = document.getElementById(idGrid);

        var offset = 35;

        if (grid.childElementCount > 1) {
            grid = grid.children[1];
            offset = 70;
        } else {
            grid = grid.children[0];
        }

        var element = grid.children[0].children[2].querySelector('.rz-data-row');
        var rectRow = element.getBoundingClientRect();
        var rowHeight = rectRow.bottom - rectRow.top;
        var elementPosition = rowHeight * (index + 1);
        var offsetPosition = elementPosition - offset;

        grid.scrollTo({
            top: offsetPosition,
            behavior: 'instant'
        });

    }, 100)
}

function radzenNumberFocusAndSelectByName(name) {
    const input = document.getElementsByName(name)[0];
    if (input != null) {
        input.focus();
        input.select();
    }
}

function radzenNumberFocusAndSelectById(id) {
    const input = document.getElementById(id).children[0];
    if (input != null) {
        input.focus();
        input.select();
    }
}

window.radzenNumericPasteHandler = function (inputName) {
    const selector = `input[name='${inputName}']`;
    const input = document.querySelector(selector);

    if (!input) return;

    input.addEventListener("paste", function (e) {
        e.preventDefault();
        const text = (e.clipboardData || window.clipboardData).getData("text");

        let clean = text.replace(/[^\d.,]/g, "");

        const lastComma = clean.lastIndexOf(",");
        const lastDot = clean.lastIndexOf(".");
        let decimalSeparator = null;

        if (lastComma > lastDot) decimalSeparator = ",";
        else if (lastDot > lastComma) decimalSeparator = ".";

        if (decimalSeparator) {
            const regex = new RegExp(`[^\\d${decimalSeparator}]`, "g");
            clean = clean.replace(regex, "");
            clean = clean.replace(decimalSeparator, ".");
        } else {
            clean = clean.replace(/[^\d]/g, "");
        }

        const value = parseFloat(clean);
        if (!isNaN(value)) {
            this.value = value;
            this.dispatchEvent(new Event('input', { bubbles: true }));
            this.dispatchEvent(new Event('change', { bubbles: true }));
        }
    });
};


function radzenFocusAndSelectById(id) {
    const input = document.getElementById(id);
    input.focus();
    input.select();
}

function dataGridNavigation(arrow, idGrid, cantCols) {
    const inputsArray = Array.from(document.getElementById(idGrid).querySelectorAll('input.editable-cell'));
    const currentIndex = inputsArray.indexOf(document.activeElement);

    let nextIndex;
    switch (arrow) {
        case 'ArrowRight':
            nextIndex = currentIndex + 1;
            break;
        case 'ArrowLeft':
            nextIndex = currentIndex - 1;
            break;
        case 'ArrowUp':
            nextIndex = currentIndex - cantCols;
            break;
        case 'ArrowDown':
        case 'Enter':
            nextIndex = currentIndex + cantCols;
            break;
    }

    while (nextIndex >= 0 && nextIndex < inputsArray.length) {
        const input = inputsArray[nextIndex];

        if (!input.disabled) {
            input.focus();
            input.select();
            return;
        }

        switch (arrow) {
            case 'ArrowRight':
                nextIndex++;
                break;
            case 'ArrowLeft':
                nextIndex--;
                break;
            case 'ArrowUp':
                nextIndex -= cantCols;
                break;
            case 'ArrowDown':
            case 'Enter':
                nextIndex += cantCols;
                break;
        }
    }
}
function ScrollGridToSelected(idGrid) {
    setTimeout(function () {
        var grid = document.getElementById(idGrid);
        var offset = 30;
        if (grid.childElementCount > 1) {
            grid = grid.children[1];
            offset = 70;
        } else {
            grid = grid.children[0];
        }
        var element = grid.querySelector("tbody").querySelector(".rz-state-highlight");
        if (element != null) {
            var bodyRect = grid.getBoundingClientRect().top;
            var elementRect = element.getBoundingClientRect().top;
            var elementPosition = elementRect - bodyRect;
            var offsetPosition = elementPosition - offset;

            grid.scrollTo({
                top: offsetPosition,
                behavior: 'instant'
            });
        }
    }, 200)
}

// SCRUM-171: navegación con flechas / Enter entre los inputs .editable-cell de una grilla.
// Se resuelve por fila y columna (no por índice global), así funciona con la grilla virtualizada
// y sin ida y vuelta a .NET por cada tecla. Se registra una sola vez por grilla.
function gridNavegacionTeclado(idGrid) {
    window.__gridNavegacion = window.__gridNavegacion || {};
    if (window.__gridNavegacion[idGrid]) return;
    window.__gridNavegacion[idGrid] = true;

    // La grilla está virtualizada: al scrollear saca del DOM las filas que no se ven. Si la celda que
    // se está editando sale del DOM con el foco, el navegador no dispara "change" y lo tipeado se pierde
    // (el usuario cargaba una cantidad, scrolleaba con la rueda sin Enter/Tab y el producto quedaba en 0).
    // Antes de scrollear (rueda/touchpad o click en la barra) se confirma la celda sacándole el foco.
    // No se escucha "scroll": la navegación con flechas hace scrollIntoView y perdería el foco recién movido.
    const confirmarCeldaEnEdicion = function (e) {
        const a = document.activeElement;
        if (!a || !a.classList || !a.classList.contains('editable-cell') || e.target === a) return;
        const grid = document.getElementById(idGrid);
        if (grid && grid.contains(a)) a.blur();
    };
    document.addEventListener('wheel', confirmarCeldaEnEdicion, { capture: true, passive: true });
    document.addEventListener('pointerdown', confirmarCeldaEnEdicion, true);

    // Cantidades (inputmode numeric): si lo tipeado no es un entero, ParseEntero (OrdenCarga) lo deja en 0
    // y avisa. Si el producto ya estaba en 0 Blazor no redibuja el input y seguía mostrando "1,5":
    // se pone en 0 después de que .NET procesó el change. "10," / "10.00" sí son válidos (toman 10).
    document.addEventListener('change', function (e) {
        const t = e.target;
        if (!t.classList || !t.classList.contains('editable-cell') || t.getAttribute('inputmode') !== 'numeric') return;
        const grid = document.getElementById(idGrid);
        if (!grid || !grid.contains(t)) return;
        const v = t.value.trim();
        const m = /^[-+]?(\d+)([.,]0*)?$/.exec(v);
        if (v === '' || (m && Number(m[1]) <= 2147483647)) return; // mismo criterio que int.TryParse
        setTimeout(function () { t.value = '0'; }, 0);
    }, true);

    document.addEventListener('keydown', function (e) {
        const t = e.target;
        if (!t.classList || !t.classList.contains('editable-cell')) return;
        const grid = document.getElementById(idGrid);
        if (!grid || !grid.contains(t)) return;
        const k = e.key;
        if (!['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Enter'].includes(k)) return;
        e.preventDefault();

        const sel = 'input.editable-cell:not([disabled])';
        const fila = t.closest('tr');
        const enFila = Array.from(fila.querySelectorAll(sel));
        const col = enFila.indexOf(t);
        let destino = null;

        if (k === 'ArrowRight') destino = enFila[col + 1] || null;
        else if (k === 'ArrowLeft') destino = col > 0 ? enFila[col - 1] : null;
        else {
            const sube = k === 'ArrowUp';
            let r = sube ? fila.previousElementSibling : fila.nextElementSibling;
            while (r && !destino) {
                const inputs = r.querySelectorAll(sel);
                if (inputs.length) destino = inputs[Math.min(col, inputs.length - 1)];
                r = sube ? r.previousElementSibling : r.nextElementSibling;
            }
        }

        if (destino) {
            destino.focus();
            destino.select();
            destino.scrollIntoView({ block: 'nearest' });
        } else if (k === 'Enter') {
            // Última fila: confirmar el valor igual
            t.dispatchEvent(new Event('change', { bubbles: true }));
        }
    });
}
