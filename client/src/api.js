const API_BASE_URL = (
    import.meta.env.VITE_API_URL || 'http://localhost:8080'
).replace(/\/+$/, '')

export const API_URL = API_BASE_URL

// Ошибка API с понятным для пользователя текстом и HTTP-кодом.
export class ApiError extends Error {
    constructor(message, status, data = null) {
        super(message)
        this.name = 'ApiError'
        this.status = status
        this.data = data
    }
}

// Извлекает понятный текст из тела ошибки в любом из форматов API:
// { message }, { detail }, { errors: [...] } или { errors: { поле: [...] } }, { title }.
export function getApiErrorMessage(data, status) {
    if (typeof data === 'string' && data) return data

    if (data && typeof data === 'object') {
        if (data.message) return data.message
        if (data.detail) return data.detail

        if (data.errors) {
            const items = Array.isArray(data.errors)
                ? data.errors
                : Object.values(data.errors).flat()

            const messages = items
                .map((item) => (typeof item === 'string' ? item : item?.message))
                .filter(Boolean)

            if (messages.length > 0) return messages.join(' ')
        }

        if (data.title) return data.title
    }

    return `Ошибка сервера: ${status}`
}

export function getAuthToken() {
    return localStorage.getItem('accessToken')
}

// Событие рассылается, когда токен больше недействителен: приложение
// переключается в режим гостя и предлагает войти заново.
export const UNAUTHORIZED_EVENT = 'cinema:unauthorized'

export async function request(
    path,
    { method = 'GET', body, auth = false, responseType = 'json' } = {},
) {
    const headers = {}
    const isFormData =
        typeof FormData !== 'undefined' && body instanceof FormData

    if (auth) {
        const token = getAuthToken()

        if (!token) {
            throw new ApiError('Необходимо войти в аккаунт.', 401)
        }

        headers.Authorization = `Bearer ${token}`
    }

    if (body !== undefined && !isFormData) {
        headers['Content-Type'] = 'application/json'
    }

    let response

    try {
        response = await fetch(`${API_BASE_URL}${path}`, {
            method,
            headers,
            body:
                body === undefined
                    ? undefined
                    : isFormData
                        ? body
                        : JSON.stringify(body),
        })
    } catch {
        throw new ApiError(
            'Не удалось связаться с сервером. Проверьте подключение.',
            0,
        )
    }

    const data = response.ok && responseType === 'blob'
        ? await response.blob()
        : await response.json().catch(() => null)

    if (!response.ok) {
        const sessionExpired = auth && response.status === 401

        if (sessionExpired) {
            // Токен больше недействителен: пользователь должен войти заново.
            localStorage.removeItem('accessToken')
            window.dispatchEvent(new Event(UNAUTHORIZED_EVENT))
        }

        throw new ApiError(
            sessionExpired && !(data && (data.message || data.detail))
                ? 'Сессия истекла. Войдите в аккаунт снова.'
                : getApiErrorMessage(data, response.status),
            response.status,
            data,
        )
    }

    return data
}

export const api = {
    getProfile: () => request('/api/Profile', { auth: true }),

    uploadAvatar: (file) => {
        const body = new FormData()
        body.append('file', file)

        return request('/api/Profile/avatar', {
            method: 'POST',
            body,
            auth: true,
        })
    },

    deleteAvatar: () =>
        request('/api/Profile/avatar', { method: 'DELETE', auth: true }),

    getSessionSeats: (sessionId) =>
        request(`/api/Bookings/sessions/${sessionId}/seats`),

    purchase: (sessionId, seatIds) =>
        request('/api/Bookings', {
            method: 'POST',
            body: { sessionId, seatIds },
            auth: true,
        }),

    getMyTickets: () => request('/api/Bookings/my', { auth: true }),

    refundTicket: (ticketId) =>
        request(`/api/Tickets/${ticketId}/refund`, {
            method: 'POST',
            auth: true,
        }),

    getTicketQrCode: (ticketId) =>
        request(`/api/Tickets/${ticketId}/qr`, {
            auth: true,
            responseType: 'blob',
        }),

    downloadTicketPdf: (ticketId) =>
        request(`/api/Tickets/${ticketId}/pdf`, {
            auth: true,
            responseType: 'blob',
        }),

    sendTicketEmail: (ticketId) =>
        request(`/api/Tickets/${ticketId}/email`, {
            method: 'POST',
            auth: true,
        }),

    verifyTicket: (number, code) => {
        const query = new URLSearchParams({ number, code })
        return request(`/api/Tickets/verify?${query}`)
    },

    getTransactions: () => request('/api/Transactions', { auth: true }),
}
