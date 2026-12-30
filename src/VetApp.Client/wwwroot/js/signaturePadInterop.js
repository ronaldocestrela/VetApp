// Módulo JS Interop para desenho livre de assinatura visual (rubrica) em <canvas> transparente
// com suporte a mouse, caneta e toque (PointerEvents) no VetApp PWA.
(function () {
    const pads = new Map();

    function obterPosicao(canvas, evento) {
        const rect = canvas.getBoundingClientRect();
        const scaleX = canvas.width / rect.width;
        const scaleY = canvas.height / rect.height;
        return {
            x: (evento.clientX - rect.left) * scaleX,
            y: (evento.clientY - rect.top) * scaleY
        };
    }

    window.vetAppSignaturePad = {
        inicializar(canvasId) {
            const canvas = document.getElementById(canvasId);
            if (!canvas) return false;

            this.destruir(canvasId);

            const ctx = canvas.getContext('2d');
            ctx.lineCap = 'round';
            ctx.lineJoin = 'round';
            ctx.strokeStyle = '#03173D';
            ctx.lineWidth = 2.6;

            const state = {
                canvas,
                ctx,
                desenhando: false,
                temDesenho: false,
                handlers: {}
            };

            const onPointerDown = (e) => {
                e.preventDefault();
                canvas.setPointerCapture(e.pointerId);
                const pos = obterPosicao(canvas, e);
                state.desenhando = true;
                ctx.beginPath();
                ctx.moveTo(pos.x, pos.y);
                ctx.lineTo(pos.x + 0.1, pos.y + 0.1);
                ctx.stroke();
                state.temDesenho = true;
            };

            const onPointerMove = (e) => {
                if (!state.desenhando) return;
                e.preventDefault();
                const pos = obterPosicao(canvas, e);
                ctx.lineTo(pos.x, pos.y);
                ctx.stroke();
                state.temDesenho = true;
            };

            const onPointerUp = (e) => {
                if (!state.desenhando) return;
                state.desenhando = false;
                try {
                    canvas.releasePointerCapture(e.pointerId);
                } catch (_) {
                    // Ignora caso pointer capture já tenha sido liberado.
                }
            };

            canvas.addEventListener('pointerdown', onPointerDown);
            canvas.addEventListener('pointermove', onPointerMove);
            canvas.addEventListener('pointerup', onPointerUp);
            canvas.addEventListener('pointercancel', onPointerUp);
            canvas.addEventListener('pointerleave', onPointerUp);

            state.handlers = { onPointerDown, onPointerMove, onPointerUp };
            pads.set(canvasId, state);
            return true;
        },

        limpar(canvasId) {
            const state = pads.get(canvasId);
            if (!state) return;
            state.ctx.clearRect(0, 0, state.canvas.width, state.canvas.height);
            state.temDesenho = false;
        },

        temDesenho(canvasId) {
            const state = pads.get(canvasId);
            return Boolean(state && state.temDesenho);
        },

        async exportarPngBytes(canvasId) {
            const state = pads.get(canvasId);
            if (!state || !state.temDesenho) {
                return new Uint8Array(0);
            }

            const blob = await new Promise((resolve) => state.canvas.toBlob(resolve, 'image/png'));
            if (!blob) {
                return new Uint8Array(0);
            }

            const buffer = await blob.arrayBuffer();
            return new Uint8Array(buffer);
        },

        destruir(canvasId) {
            const state = pads.get(canvasId);
            if (!state) return;
            const { canvas, handlers } = state;
            canvas.removeEventListener('pointerdown', handlers.onPointerDown);
            canvas.removeEventListener('pointermove', handlers.onPointerMove);
            canvas.removeEventListener('pointerup', handlers.onPointerUp);
            canvas.removeEventListener('pointercancel', handlers.onPointerUp);
            canvas.removeEventListener('pointerleave', handlers.onPointerUp);
            pads.delete(canvasId);
        }
    };
})();
