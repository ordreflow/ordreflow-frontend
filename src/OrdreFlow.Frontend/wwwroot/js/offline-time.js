// IndexedDB keeps the catalog and unsent registrations across app restarts.
window.offlineTime = (() => {
    let onlineHandler;
    const open = () => new Promise((resolve, reject) => {
        const request = indexedDB.open('ordreflow-offline', 1);
        request.onupgradeneeded = () => {
            const db = request.result;
            db.createObjectStore('work');
            db.createObjectStore('pending', { keyPath: 'id' });
        };
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error);
    });

    async function read(storeName, key) {
        const db = await open();
        try {
            return await new Promise((resolve, reject) => {
                const tx = db.transaction(storeName, 'readonly');
                const request = key === undefined ? tx.objectStore(storeName).getAll() : tx.objectStore(storeName).get(key);
                request.onsuccess = () => resolve(request.result ?? null);
                request.onerror = () => reject(request.error);
                tx.onerror = () => reject(tx.error);
            });
        } finally { db.close(); }
    }

    async function write(storeName, operation) {
        const db = await open();
        try {
            await new Promise((resolve, reject) => {
                const tx = db.transaction(storeName, 'readwrite');
                operation(tx.objectStore(storeName));
                tx.oncomplete = resolve;
                tx.onerror = () => reject(tx.error);
                tx.onabort = () => reject(tx.error);
            });
        } finally { db.close(); }
    }

    return {
        isOnline: () => navigator.onLine,
        getWork: id => read('work', id),
        saveWork: (id, items) => write('work', store => store.put(items, id)),
        getPending: async id => (await read('pending')).filter(entry => entry.employeeId === id),
        savePending: entry => write('pending', store => store.put(entry)),
        deletePending: id => write('pending', store => store.delete(id)),
        watchOnline: dotnet => {
            if (onlineHandler) window.removeEventListener('online', onlineHandler);
            onlineHandler = () => dotnet.invokeMethodAsync('OnlineAsync');
            window.addEventListener('online', onlineHandler);
        },
        unwatchOnline: () => {
            if (onlineHandler) window.removeEventListener('online', onlineHandler);
            onlineHandler = undefined;
        }
    };
})();
