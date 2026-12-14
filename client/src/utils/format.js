export function formatMoney(amount) {
    return `${Number(amount ?? 0).toFixed(2)} BYN`
}

// Сумма в копейках, чтобы сложение цен не зависело от погрешности float.
export function toKopecks(amount) {
    return Math.round(Number(amount ?? 0) * 100)
}

export function formatDate(value) {
    if (!value) return ''

    return new Date(value).toLocaleDateString('ru-RU', {
        weekday: 'short',
        day: 'numeric',
        month: 'long',
    })
}

export function formatTime(value) {
    if (!value) return ''

    return new Date(value).toLocaleTimeString('ru-RU', {
        hour: '2-digit',
        minute: '2-digit',
    })
}

export function formatDateTime(value) {
    if (!value) return ''

    return new Date(value).toLocaleString('ru-RU', {
        day: 'numeric',
        month: 'short',
        hour: '2-digit',
        minute: '2-digit',
    })
}

// 1 билет, 2 билета, 5 билетов.
export function pluralTickets(count) {
    const mod10 = count % 10
    const mod100 = count % 100

    if (mod10 === 1 && mod100 !== 11) return 'билет'
    if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) {
        return 'билета'
    }

    return 'билетов'
}

export const ticketStatusLabels = {
    active: 'Действителен',
    refunded: 'Возвращён',
}

export const transactionTypeLabels = {
    top_up: 'Пополнение',
    purchase: 'Покупка билетов',
    refund: 'Возврат',
}
