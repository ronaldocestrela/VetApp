// Ditado por voz na Anamnese Geral usando Web Speech API (SpeechRecognition / webkitSpeechRecognition) com fallback gracioso.
window.vetAppSpeech = (() => {
    let recognition = null;
    let activeDotNetRef = null;
    let listening = false;

    function getSpeechRecognitionConstructor() {
        return window.SpeechRecognition || window.webkitSpeechRecognition || null;
    }

    function isSupported() {
        return getSpeechRecognitionConstructor() !== null;
    }

    function start(dotNetRef, lang) {
        stop();

        const SpeechRecognitionCtor = getSpeechRecognitionConstructor();
        if (!SpeechRecognitionCtor) {
            return {
                ok: false,
                message: "Ditado por voz não suportado neste navegador."
            };
        }

        try {
            const instance = new SpeechRecognitionCtor();
            instance.lang = lang || "pt-BR";
            instance.continuous = true;
            instance.interimResults = true;
            instance.maxAlternatives = 1;

            recognition = instance;
            activeDotNetRef = dotNetRef;
            listening = true;

            instance.onresult = (event) => {
                if (!listening || !activeDotNetRef || !event || !event.results) {
                    return;
                }

                let finalTranscript = "";
                let interimTranscript = "";

                for (let i = event.resultIndex; i < event.results.length; i++) {
                    const result = event.results[i];
                    if (!result || !result[0] || !result[0].transcript) {
                        continue;
                    }

                    if (result.isFinal) {
                        finalTranscript += result[0].transcript;
                    } else {
                        interimTranscript += result[0].transcript;
                    }
                }

                if (finalTranscript.trim().length > 0) {
                    activeDotNetRef.invokeMethodAsync("OnSpeechResult", finalTranscript.trim(), true).catch(() => { });
                } else if (interimTranscript.trim().length > 0) {
                    activeDotNetRef.invokeMethodAsync("OnSpeechResult", interimTranscript.trim(), false).catch(() => { });
                }
            };

            instance.onerror = (event) => {
                const code = event && event.error ? String(event.error) : "unknown";
                const ref = activeDotNetRef;
                cleanup();
                if (ref) {
                    ref.invokeMethodAsync("OnSpeechError", code).catch(() => { });
                }
            };

            instance.onend = () => {
                const ref = activeDotNetRef;
                cleanup();
                if (ref) {
                    ref.invokeMethodAsync("OnSpeechEnded").catch(() => { });
                }
            };

            instance.start();
            return { ok: true, message: null };
        } catch {
            cleanup();
            return {
                ok: false,
                message: "Não foi possível iniciar o reconhecimento de voz. Verifique as permissões do microfone."
            };
        }
    }

    function stop() {
        const instance = recognition;
        listening = false;
        recognition = null;
        activeDotNetRef = null;

        if (instance) {
            try {
                instance.onresult = null;
                instance.onerror = null;
                instance.onend = null;
                instance.stop();
            } catch {
                // Ignora caso o reconhecimento já tenha sido encerrado pelo navegador.
            }
        }
    }

    function cleanup() {
        listening = false;
        recognition = null;
        activeDotNetRef = null;
    }

    return { isSupported, start, stop };
})();
