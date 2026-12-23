// Camada JavaScript offline do VetApp PWA:
// 1) SQLite WASM (sql.js) com persistência binária em IndexedDB
// 2) Monitoramento de conectividade (navigator.onLine)
// 3) Download e compartilhamento nativo de PDF (Web Share API + fallback Blob)
(function () {
    const IDB_NAME = 'vetapp-sqlite-storage';
    const IDB_STORE = 'databases';
    const IDB_KEY = 'vetapp_offline_v1';

    let dbPromise = null;
    let dbInstance = null;
    let connectivityListeners = new Map();

    function openIdb() {
        return new Promise((resolve, reject) => {
            const req = indexedDB.open(IDB_NAME, 1);
            req.onupgradeneeded = () => {
                const db = req.result;
                if (!db.objectStoreNames.contains(IDB_STORE)) {
                    db.createObjectStore(IDB_STORE);
                }
            };
            req.onsuccess = () => resolve(req.result);
            req.onerror = () => reject(req.error);
        });
    }

    async function loadBinaryFromIdb() {
        const idb = await openIdb();
        return new Promise((resolve, reject) => {
            const tx = idb.transaction(IDB_STORE, 'readonly');
            const store = tx.objectStore(IDB_STORE);
            const req = store.get(IDB_KEY);
            req.onsuccess = () => resolve(req.result || null);
            req.onerror = () => reject(req.error);
        });
    }

    async function saveBinaryToIdb(uint8Array) {
        const idb = await openIdb();
        return new Promise((resolve, reject) => {
            const tx = idb.transaction(IDB_STORE, 'readwrite');
            const store = tx.objectStore(IDB_STORE);
            const req = store.put(uint8Array, IDB_KEY);
            req.onsuccess = () => resolve();
            req.onerror = () => reject(req.error);
        });
    }

    async function persistDb() {
        if (!dbInstance) return;
        const exported = dbInstance.export();
        await saveBinaryToIdb(exported);
    }

    async function ensureDb() {
        if (dbInstance) {
            return dbInstance;
        }

        if (!dbPromise) {
            dbPromise = (async () => {
                if (typeof initSqlJs !== 'function') {
                    throw new Error('Runtime sql.js (SQLite WASM) não foi carregado.');
                }

                const SQL = await initSqlJs({
                    locateFile: file => `lib/sqljs/${file}`
                });

                let savedBytes = null;
                try {
                    savedBytes = await loadBinaryFromIdb();
                } catch (e) {
                    console.warn('VetApp Offline: não foi possível ler IndexedDB, iniciando novo banco SQLite.', e);
                }

                const db = savedBytes ? new SQL.Database(new Uint8Array(savedBytes)) : new SQL.Database();

                db.run(`
                    CREATE TABLE IF NOT EXISTS pacientes_cache (
                        veterinario_id TEXT NOT NULL,
                        animal_id TEXT NOT NULL,
                        payload_json TEXT NOT NULL,
                        atualizado_em_utc TEXT NOT NULL,
                        PRIMARY KEY (veterinario_id, animal_id)
                    );
                    CREATE TABLE IF NOT EXISTS rascunhos_atendimento (
                        local_id TEXT PRIMARY KEY,
                        veterinario_id TEXT NOT NULL,
                        animal_id TEXT NOT NULL,
                        status INTEGER NOT NULL,
                        payload_json TEXT NOT NULL,
                        atualizado_em_utc TEXT NOT NULL,
                        ultimo_erro TEXT NULL,
                        atendimento_remoto_id TEXT NULL
                    );
                    CREATE INDEX IF NOT EXISTS ix_rascunhos_vet_status
                        ON rascunhos_atendimento (veterinario_id, status, atualizado_em_utc);
                    CREATE TABLE IF NOT EXISTS animais_pendentes (
                        local_animal_id TEXT PRIMARY KEY,
                        veterinario_id TEXT NOT NULL,
                        status INTEGER NOT NULL,
                        payload_json TEXT NOT NULL,
                        atualizado_em_utc TEXT NOT NULL,
                        ultimo_erro TEXT NULL,
                        animal_remoto_id TEXT NULL
                    );
                    CREATE INDEX IF NOT EXISTS ix_animais_pendentes_vet_status
                        ON animais_pendentes (veterinario_id, status, atualizado_em_utc);
                    CREATE TABLE IF NOT EXISTS proprietarios_pendentes_cache (
                        veterinario_id TEXT NOT NULL,
                        proprietario_id TEXT NOT NULL,
                        payload_json TEXT NOT NULL,
                        atualizado_em_utc TEXT NOT NULL,
                        PRIMARY KEY (veterinario_id, proprietario_id)
                    );
                    CREATE TABLE IF NOT EXISTS vacinas_pendentes (
                        local_id TEXT PRIMARY KEY,
                        client_request_id TEXT NOT NULL UNIQUE,
                        usuario_id TEXT NOT NULL,
                        animal_id TEXT NOT NULL,
                        status INTEGER NOT NULL,
                        payload_json TEXT NOT NULL,
                        atualizado_em_utc TEXT NOT NULL,
                        ultimo_erro TEXT NULL,
                        vacina_remota_id TEXT NULL
                    );
                    CREATE INDEX IF NOT EXISTS ix_vacinas_pendentes_user_status
                        ON vacinas_pendentes (usuario_id, status, atualizado_em_utc);
                    CREATE TABLE IF NOT EXISTS pesagens_pendentes (
                        local_id TEXT PRIMARY KEY,
                        client_request_id TEXT NOT NULL UNIQUE,
                        usuario_id TEXT NOT NULL,
                        animal_id TEXT NOT NULL,
                        status INTEGER NOT NULL,
                        payload_json TEXT NOT NULL,
                        atualizado_em_utc TEXT NOT NULL,
                        ultimo_erro TEXT NULL,
                        pesagem_remota_id TEXT NULL
                    );
                    CREATE INDEX IF NOT EXISTS ix_pesagens_pendentes_user_status
                        ON pesagens_pendentes (usuario_id, status, atualizado_em_utc);
                `);

                dbInstance = db;
                await persistDb();
                return db;
            })();
        }

        return dbPromise;
    }

    function queryAllPayloads(db, sql, params) {
        const stmt = db.prepare(sql);
        const results = [];
        try {
            stmt.bind(params);
            while (stmt.step()) {
                const row = stmt.get();
                if (row && row.length > 0 && row[0] !== null) {
                    results.push(String(row[0]));
                }
            }
        } finally {
            stmt.free();
        }
        return results;
    }

    window.vetAppOffline = {
        async salvarCachePacientes(veterinarioId, itens) {
            const db = await ensureDb();
            db.run('BEGIN TRANSACTION;');
            try {
                db.run('DELETE FROM pacientes_cache WHERE veterinario_id = ?;', [veterinarioId]);
                const stmt = db.prepare(
                    'INSERT OR REPLACE INTO pacientes_cache (veterinario_id, animal_id, payload_json, atualizado_em_utc) VALUES (?, ?, ?, ?);'
                );
                try {
                    for (const item of itens) {
                        stmt.run([veterinarioId, item.animalId, item.payloadJson, item.atualizadoEmUtc]);
                    }
                } finally {
                    stmt.free();
                }
                db.run('COMMIT;');
            } catch (err) {
                db.run('ROLLBACK;');
                throw err;
            }
            await persistDb();
        },

        async listarCachePacientes(veterinarioId) {
            const db = await ensureDb();
            return queryAllPayloads(
                db,
                'SELECT payload_json FROM pacientes_cache WHERE veterinario_id = ? ORDER BY atualizado_em_utc DESC;',
                [veterinarioId]
            );
        },

        async obterPacienteCache(veterinarioId, animalId) {
            const db = await ensureDb();
            const rows = queryAllPayloads(
                db,
                'SELECT payload_json FROM pacientes_cache WHERE veterinario_id = ? AND animal_id = ? LIMIT 1;',
                [veterinarioId, animalId]
            );
            return rows.length > 0 ? rows[0] : null;
        },

        async salvarRascunho(item) {
            const db = await ensureDb();
            db.run(
                `INSERT OR REPLACE INTO rascunhos_atendimento
                    (local_id, veterinario_id, animal_id, status, payload_json, atualizado_em_utc, ultimo_erro, atendimento_remoto_id)
                 VALUES (?, ?, ?, ?, ?, ?, ?, ?);`,
                [
                    item.localId,
                    item.veterinarioId,
                    item.animalId,
                    item.status,
                    item.payloadJson,
                    item.atualizadoEmUtc,
                    item.ultimoErro || null,
                    item.atendimentoRemotoId || null
                ]
            );
            await persistDb();
        },

        async obterRascunhoPorId(localId) {
            const db = await ensureDb();
            const rows = queryAllPayloads(
                db,
                'SELECT payload_json FROM rascunhos_atendimento WHERE local_id = ? LIMIT 1;',
                [localId]
            );
            return rows.length > 0 ? rows[0] : null;
        },

        async listarRascunhos(veterinarioId, statusFiltro) {
            const db = await ensureDb();
            if (statusFiltro !== null && statusFiltro !== undefined) {
                return queryAllPayloads(
                    db,
                    'SELECT payload_json FROM rascunhos_atendimento WHERE veterinario_id = ? AND status = ? ORDER BY atualizado_em_utc ASC;',
                    [veterinarioId, statusFiltro]
                );
            }

            return queryAllPayloads(
                db,
                'SELECT payload_json FROM rascunhos_atendimento WHERE veterinario_id = ? ORDER BY atualizado_em_utc DESC;',
                [veterinarioId]
            );
        },

        async removerRascunho(localId) {
            const db = await ensureDb();
            db.run('DELETE FROM rascunhos_atendimento WHERE local_id = ?;', [localId]);
            await persistDb();
        },

        async contarRascunhosPorStatus(veterinarioId, status) {
            const db = await ensureDb();
            const stmt = db.prepare(
                'SELECT COUNT(1) FROM rascunhos_atendimento WHERE veterinario_id = ? AND status = ?;'
            );
            try {
                stmt.bind([veterinarioId, status]);
                if (stmt.step()) {
                    return Number(stmt.get()[0]) || 0;
                }
                return 0;
            } finally {
                stmt.free();
            }
        },

        async salvarAnimalPendente(item) {
            const db = await ensureDb();
            db.run(
                `INSERT OR REPLACE INTO animais_pendentes
                    (local_animal_id, veterinario_id, status, payload_json, atualizado_em_utc, ultimo_erro, animal_remoto_id)
                 VALUES (?, ?, ?, ?, ?, ?, ?);`,
                [
                    item.localAnimalId,
                    item.veterinarioId,
                    item.status,
                    item.payloadJson,
                    item.atualizadoEmUtc,
                    item.ultimoErro || null,
                    item.animalRemotoId || null
                ]
            );
            await persistDb();
        },

        async obterAnimalPendentePorId(localAnimalId) {
            const db = await ensureDb();
            const rows = queryAllPayloads(
                db,
                'SELECT payload_json FROM animais_pendentes WHERE local_animal_id = ? LIMIT 1;',
                [localAnimalId]
            );
            return rows.length > 0 ? rows[0] : null;
        },

        async listarAnimaisPendentes(veterinarioId, statusFiltro) {
            const db = await ensureDb();
            if (statusFiltro !== null && statusFiltro !== undefined) {
                return queryAllPayloads(
                    db,
                    'SELECT payload_json FROM animais_pendentes WHERE veterinario_id = ? AND status = ? ORDER BY atualizado_em_utc ASC;',
                    [veterinarioId, statusFiltro]
                );
            }

            return queryAllPayloads(
                db,
                'SELECT payload_json FROM animais_pendentes WHERE veterinario_id = ? ORDER BY atualizado_em_utc DESC;',
                [veterinarioId]
            );
        },

        async removerAnimalPendente(localAnimalId) {
            const db = await ensureDb();
            db.run('DELETE FROM animais_pendentes WHERE local_animal_id = ?;', [localAnimalId]);
            await persistDb();
        },

        async salvarCacheProprietariosPendentes(veterinarioId, itens) {
            const db = await ensureDb();
            db.run('BEGIN TRANSACTION;');
            try {
                db.run('DELETE FROM proprietarios_pendentes_cache WHERE veterinario_id = ?;', [veterinarioId]);
                const stmt = db.prepare(
                    'INSERT OR REPLACE INTO proprietarios_pendentes_cache (veterinario_id, proprietario_id, payload_json, atualizado_em_utc) VALUES (?, ?, ?, ?);'
                );
                try {
                    for (const item of itens) {
                        stmt.run([veterinarioId, item.proprietarioId, item.payloadJson, item.atualizadoEmUtc]);
                    }
                } finally {
                    stmt.free();
                }
                db.run('COMMIT;');
            } catch (err) {
                db.run('ROLLBACK;');
                throw err;
            }
            await persistDb();
        },

        async listarCacheProprietariosPendentes(veterinarioId) {
            const db = await ensureDb();
            return queryAllPayloads(
                db,
                'SELECT payload_json FROM proprietarios_pendentes_cache WHERE veterinario_id = ? ORDER BY atualizado_em_utc DESC;',
                [veterinarioId]
            );
        },

        async salvarVacinaPendente(item) {
            const db = await ensureDb();
            db.run(
                `INSERT OR REPLACE INTO vacinas_pendentes
                    (local_id, client_request_id, usuario_id, animal_id, status, payload_json, atualizado_em_utc, ultimo_erro, vacina_remota_id)
                 VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?);`,
                [
                    item.localId,
                    item.clientRequestId,
                    item.usuarioId,
                    item.animalId,
                    item.status,
                    item.payloadJson,
                    item.atualizadoEmUtc,
                    item.ultimoErro || null,
                    item.vacinaRemotaId || null
                ]
            );
            await persistDb();
        },

        async listarVacinasPendentes(usuarioId, statusFiltro) {
            const db = await ensureDb();
            if (statusFiltro !== null && statusFiltro !== undefined) {
                return queryAllPayloads(
                    db,
                    'SELECT payload_json FROM vacinas_pendentes WHERE usuario_id = ? AND status = ? ORDER BY atualizado_em_utc ASC;',
                    [usuarioId, statusFiltro]
                );
            }

            return queryAllPayloads(
                db,
                'SELECT payload_json FROM vacinas_pendentes WHERE usuario_id = ? ORDER BY atualizado_em_utc DESC;',
                [usuarioId]
            );
        },

        async removerVacinaPendente(localId) {
            const db = await ensureDb();
            db.run('DELETE FROM vacinas_pendentes WHERE local_id = ?;', [localId]);
            await persistDb();
        },

        async contarVacinasPorStatus(usuarioId, status) {
            const db = await ensureDb();
            const stmt = db.prepare(
                'SELECT COUNT(*) FROM vacinas_pendentes WHERE usuario_id = ? AND status = ?;'
            );
            try {
                stmt.bind([usuarioId, status]);
                return stmt.step() ? Number(stmt.get()[0]) : 0;
            } finally {
                stmt.free();
            }
        },

        async salvarPesagemPendente(item) {
            const db = await ensureDb();
            db.run(
                `INSERT OR REPLACE INTO pesagens_pendentes
                    (local_id, client_request_id, usuario_id, animal_id, status, payload_json, atualizado_em_utc, ultimo_erro, pesagem_remota_id)
                 VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?);`,
                [
                    item.localId,
                    item.clientRequestId,
                    item.usuarioId,
                    item.animalId,
                    item.status,
                    item.payloadJson,
                    item.atualizadoEmUtc,
                    item.ultimoErro || null,
                    item.pesagemRemotaId || null
                ]
            );
            await persistDb();
        },

        async listarPesagensPendentes(usuarioId, statusFiltro) {
            const db = await ensureDb();
            if (statusFiltro !== null && statusFiltro !== undefined) {
                return queryAllPayloads(
                    db,
                    'SELECT payload_json FROM pesagens_pendentes WHERE usuario_id = ? AND status = ? ORDER BY atualizado_em_utc ASC;',
                    [usuarioId, statusFiltro]
                );
            }

            return queryAllPayloads(
                db,
                'SELECT payload_json FROM pesagens_pendentes WHERE usuario_id = ? ORDER BY atualizado_em_utc DESC;',
                [usuarioId]
            );
        },

        async removerPesagemPendente(localId) {
            const db = await ensureDb();
            db.run('DELETE FROM pesagens_pendentes WHERE local_id = ?;', [localId]);
            await persistDb();
        },

        async contarPesagensPorStatus(usuarioId, status) {
            const db = await ensureDb();
            const stmt = db.prepare(
                'SELECT COUNT(*) FROM pesagens_pendentes WHERE usuario_id = ? AND status = ?;'
            );
            try {
                stmt.bind([usuarioId, status]);
                return stmt.step() ? Number(stmt.get()[0]) : 0;
            } finally {
                stmt.free();
            }
        },

        async limparDadosVeterinario(veterinarioId, incluirRascunhosNaoSincronizados) {
            const db = await ensureDb();
            db.run('DELETE FROM pacientes_cache WHERE veterinario_id = ?;', [veterinarioId]);
            db.run('DELETE FROM proprietarios_pendentes_cache WHERE veterinario_id = ?;', [veterinarioId]);
            if (incluirRascunhosNaoSincronizados) {
                db.run('DELETE FROM rascunhos_atendimento WHERE veterinario_id = ?;', [veterinarioId]);
                db.run('DELETE FROM animais_pendentes WHERE veterinario_id = ?;', [veterinarioId]);
                db.run('DELETE FROM vacinas_pendentes WHERE usuario_id = ?;', [veterinarioId]);
                db.run('DELETE FROM pesagens_pendentes WHERE usuario_id = ?;', [veterinarioId]);
            } else {
                // Remove apenas os já sincronizados, preservando rascunhos/pendentes se o usuário optou por mantê-los.
                db.run('DELETE FROM rascunhos_atendimento WHERE veterinario_id = ? AND status = 3;', [veterinarioId]);
                db.run('DELETE FROM animais_pendentes WHERE veterinario_id = ? AND status = 3;', [veterinarioId]);
                db.run('DELETE FROM vacinas_pendentes WHERE usuario_id = ? AND status = 3;', [veterinarioId]);
                db.run('DELETE FROM pesagens_pendentes WHERE usuario_id = ? AND status = 3;', [veterinarioId]);
            }
            await persistDb();
        },

        isOnline() {
            return navigator.onLine !== false;
        },

        registerConnectivityListener(id, dotNetRef) {
            const onOnline = () => dotNetRef.invokeMethodAsync('OnConnectivityChanged', true);
            const onOffline = () => dotNetRef.invokeMethodAsync('OnConnectivityChanged', false);
            window.addEventListener('online', onOnline);
            window.addEventListener('offline', onOffline);
            connectivityListeners.set(id, { onOnline, onOffline });
            return navigator.onLine !== false;
        },

        unregisterConnectivityListener(id) {
            const entry = connectivityListeners.get(id);
            if (!entry) return;
            window.removeEventListener('online', entry.onOnline);
            window.removeEventListener('offline', entry.onOffline);
            connectivityListeners.delete(id);
        },

        async baixarOuCompartilharArquivo(bytes, fileName, contentType, title) {
            const mime = contentType && contentType.trim() ? contentType.trim() : 'application/octet-stream';
            const uint8 = bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes);
            const blob = new Blob([uint8], { type: mime });

            // Tenta Web Share API (mobile Android/iOS) com fallback transparente para download.
            try {
                if (typeof navigator.share === 'function' && typeof File === 'function') {
                    const file = new File([blob], fileName, { type: mime });
                    if (typeof navigator.canShare === 'function' && navigator.canShare({ files: [file] })) {
                        await navigator.share({
                            title: title || 'Documento — VetPorte',
                            files: [file]
                        });
                        return 'shared';
                    }
                }
            } catch (err) {
                if (err && err.name === 'AbortError') {
                    return 'cancelled';
                }
                console.warn('VetApp Arquivo: Web Share indisponível, executando download direto.', err);
            }

            const url = URL.createObjectURL(blob);
            try {
                const a = document.createElement('a');
                a.href = url;
                a.download = fileName;
                a.style.display = 'none';
                document.body.appendChild(a);
                a.click();
                document.body.removeChild(a);
            } finally {
                setTimeout(() => URL.revokeObjectURL(url), 1000);
            }
            return 'downloaded';
        },

        async baixarOuCompartilharPdf(bytes, fileName, title) {
            return await this.baixarOuCompartilharArquivo(
                bytes,
                fileName,
                'application/pdf',
                title || 'Ficha de Atendimento Clínico — VetPorte');
        },

        async compartilharPdfWhatsApp(bytes, fileName, title, textoWhatsapp) {
            const uint8 = bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes);
            const blob = new Blob([uint8], { type: 'application/pdf' });

            // Em mobile, tenta compartilhar diretamente o arquivo PDF via Web Share API (inclui WhatsApp nativo).
            try {
                if (typeof navigator.share === 'function' && typeof File === 'function') {
                    const file = new File([blob], fileName, { type: 'application/pdf' });
                    if (typeof navigator.canShare === 'function' && navigator.canShare({ files: [file] })) {
                        await navigator.share({
                            title: title || 'Documento Clínico — VetPorte',
                            text: textoWhatsapp || '',
                            files: [file]
                        });
                        return 'shared';
                    }
                }
            } catch (err) {
                if (err && err.name === 'AbortError') {
                    return 'cancelled';
                }
                console.warn('VetApp WhatsApp: Web Share indisponível, usando fallback download + wa.me.', err);
            }

            // Fallback: baixa o PDF localmente e abre link wa.me com resumo pronto para envio.
            const url = URL.createObjectURL(blob);
            try {
                const a = document.createElement('a');
                a.href = url;
                a.download = fileName;
                a.style.display = 'none';
                document.body.appendChild(a);
                a.click();
                document.body.removeChild(a);
            } finally {
                setTimeout(() => URL.revokeObjectURL(url), 1000);
            }

            const mensagem = encodeURIComponent(textoWhatsapp || `Documento clínico VetPorte (${fileName})`);
            window.open(`https://wa.me/?text=${mensagem}`, '_blank', 'noopener,noreferrer');
            return 'whatsapp-fallback';
        }
    };
})();
