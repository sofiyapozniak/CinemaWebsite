import test from 'node:test'
import assert from 'node:assert/strict'
import { savePurchaseReturn, readPurchaseReturn, clearPurchaseReturn, returnedHoldMessage } from './purchaseReturn.js'

function storage() {
    const values = new Map()
    return { getItem: key => values.get(key), setItem: (key, value) => values.set(key, value), removeItem: key => values.delete(key) }
}

test('после обновления вкладки восстанавливаются только идентификаторы своего удержания', () => {
    const store = storage()
    savePurchaseReturn(store, 7, 42, 91)
    assert.deepEqual(readPurchaseReturn(store, 7), { userId: 7, sessionId: 42, holdId: 91, phase: 'topup' })
    assert.equal(readPurchaseReturn(store, 8), null)
})

test('пополнение меняет только этап навигации и не создаёт новый срок удержания', () => {
    const store = storage()
    const original = savePurchaseReturn(store, 7, 42, 91)
    const resumed = savePurchaseReturn(store, 7, original.sessionId, original.holdId, 'resume')
    assert.deepEqual(resumed, { ...original, phase: 'resume' })
    assert.equal(returnedHoldMessage(resumed, { holdBookingId: 91 }), '')
})

test('истёкшее или заменённое удержание показывает сообщение, не подменяя ответ сервера', () => {
    for (const holdBookingId of [null, 92]) {
        const layout = { holdBookingId, seats: [{ id: 5, state: 'held' }], serverNow: '2026-12-21T12:06:00+03:00' }
        const snapshot = structuredClone(layout)
        assert.match(returnedHoldMessage({ holdId: 91 }, layout), /Выберите свободные места заново/)
        assert.deepEqual(layout, snapshot)
    }
})

test('повреждённые или недопустимые идентификаторы не восстанавливаются', () => {
    const store = storage()
    for (const value of ['{', 'null', JSON.stringify({ userId: 7, sessionId: -1, holdId: 91, phase: 'topup' })]) {
        store.setItem('cinema.purchaseReturn', value)
        assert.equal(readPurchaseReturn(store, 7), null)
    }
})

test('выход и успешная покупка очищают контекст', () => {
    const store = storage()
    savePurchaseReturn(store, 7, 42, 91)
    clearPurchaseReturn(store)
    assert.equal(readPurchaseReturn(store, 7), null)
})

test('Auth/me userId привязывает контекст, отсутствие владельца отклоняется', () => {
    const store = storage()
    const auth = { userId: 7, email: 'test@example.invalid' }
    assert.equal(savePurchaseReturn(store, auth.id, 42, 91), null)
    store.setItem('cinema.purchaseReturn', JSON.stringify({ sessionId: 42, holdId: 91, phase: 'topup' }))
    assert.equal(readPurchaseReturn(store, undefined), null)
    savePurchaseReturn(store, auth.userId, 42, 91)
    assert.equal(readPurchaseReturn(store, auth.userId).holdId, 91)
    assert.equal(readPurchaseReturn(store, 8), null)
})
