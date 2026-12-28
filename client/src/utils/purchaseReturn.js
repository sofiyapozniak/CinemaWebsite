const key = 'cinema.purchaseReturn'

// Контекст навигации, а не разрешение на покупку. Цену, места и срок даёт сервер.
export function readPurchaseReturn(storage, userId) {
    try {
        const value = JSON.parse(storage.getItem(key))
        if (!Number.isSafeInteger(userId) || userId <= 0 || !value || value.userId !== userId ||
            !Number.isSafeInteger(value.sessionId) || value.sessionId <= 0 ||
            !Number.isSafeInteger(value.holdId) || value.holdId <= 0 ||
            !['topup', 'resume'].includes(value.phase)) return null
        return value
    } catch { return null }
}

export function savePurchaseReturn(storage, userId, sessionId, holdId, phase = 'topup') {
    if (![userId, sessionId, holdId].every(id => Number.isSafeInteger(id) && id > 0)) return null
    try { storage.setItem(key, JSON.stringify({ userId, sessionId, holdId, phase })) } catch { /* Навигация в памяти остаётся доступной. */ }
    return { userId, sessionId, holdId, phase }
}

export function clearPurchaseReturn(storage) {
    try { storage.removeItem(key) } catch { /* Хранилище вкладки может быть недоступно. */ }
}

export function returnedHoldMessage(context, layout) {
    if (!context || context.holdId === layout.holdBookingId) return ''
    return 'Прежнее удержание истекло или уже недоступно. Выберите свободные места заново. Цена и занятость обновлены.'
}
