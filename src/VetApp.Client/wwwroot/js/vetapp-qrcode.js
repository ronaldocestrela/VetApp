// Leitor de QR Code offline via câmera (BarcodeDetector nativo com fallback gracioso).
window.vetAppQrScanner = (() => {
    let activeStream = null;
    let rafId = null;
    let running = false;

    async function start(videoElementId, dotNetRef) {
        stop();

        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            return { ok: false, message: "Câmera indisponível neste navegador ou contexto (requer HTTPS)." };
        }

        if (typeof window.BarcodeDetector === "undefined") {
            return { ok: false, message: "Leitura automática de QR Code não suportada neste navegador. Informe o código manualmente." };
        }

        let detector;
        try {
            detector = new window.BarcodeDetector({ formats: ["qr_code"] });
        } catch {
            return { ok: false, message: "Formato QR Code não suportado pelo leitor nativo deste dispositivo." };
        }

        const video = document.getElementById(videoElementId);
        if (!video) {
            return { ok: false, message: "Elemento de vídeo não encontrado para iniciar a câmera." };
        }

        try {
            activeStream = await navigator.mediaDevices.getUserMedia({
                video: { facingMode: { ideal: "environment" } },
                audio: false
            });
            video.srcObject = activeStream;
            video.setAttribute("playsinline", "true");
            await video.play();
        } catch {
            stop();
            return { ok: false, message: "Não foi possível acessar a câmera. Verifique as permissões do navegador." };
        }

        running = true;

        const scanLoop = async () => {
            if (!running) return;
            try {
                if (video.readyState >= 2) {
                    const barcodes = await detector.detect(video);
                    if (barcodes && barcodes.length > 0 && barcodes[0].rawValue) {
                        const value = barcodes[0].rawValue;
                        stop();
                        await dotNetRef.invokeMethodAsync("OnQrCodeDetected", value);
                        return;
                    }
                }
            } catch {
                // Ignora falhas transitórias de frame
            }
            if (running) {
                rafId = requestAnimationFrame(scanLoop);
            }
        };

        rafId = requestAnimationFrame(scanLoop);
        return { ok: true, message: null };
    }

    function stop() {
        running = false;
        if (rafId !== null) {
            cancelAnimationFrame(rafId);
            rafId = null;
        }
        if (activeStream) {
            for (const track of activeStream.getTracks()) {
                track.stop();
            }
            activeStream = null;
        }
    }

    return { start, stop };
})();
