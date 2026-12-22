import test from 'node:test'
import assert from 'node:assert/strict'
import { holdDeadline } from './holdTimer.js'

const data = {
    holdBookingId: 7,
    serverNow: '2026-12-22T12:00:00+03:00',
    holdExpiresAt: '2026-12-22T12:05:00+03:00',
}

test('Reload uses the remaining server window and subtracts transport delay', () => {
    assert.equal(holdDeadline({ ...data, serverNow: '2026-12-22T12:04:00+03:00' }, 1000, 11000, null, 0), 61000)
})
test('Delayed response cannot extend an existing deadline', () => {
    assert.equal(holdDeadline(data, 1000, 11000, 7, 250000), 250000)
})
test('Response delayed beyond expiry has no remaining time', () => {
    assert.equal(holdDeadline(data, 1000, 401000, null, 0), 401000)
})
test('Offline countdown expires without another server response', () => {
    const deadline = holdDeadline(data, 1000, 1000, null, 0)
    assert.equal(Math.max(0, deadline - 302000), 0)
})
test('Expired hold returned by server clears the countdown', () => {
    assert.equal(holdDeadline({ holdBookingId: null }, 1000, 2000, 7, 301000), 0)
})
