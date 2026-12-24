// Subtract the entire request duration conservatively. A delayed response must
// never restart the same hold's countdown. The server still authorizes payment.
export function holdDeadline(data, sentAt, now, previousId, previousDeadline) {
    if (!data.holdBookingId || !data.holdExpiresAt) return 0
    const remaining = Date.parse(data.holdExpiresAt) - Date.parse(data.serverNow)
    if (!Number.isFinite(remaining)) return 0
    const candidate = now + Math.max(0, remaining - Math.max(0, now - sentAt))
    return previousId === data.holdBookingId ? Math.min(previousDeadline, candidate) : candidate
}
