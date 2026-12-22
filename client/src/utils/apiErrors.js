export function getApiErrorMessage(data, status) {
    if (status >= 500) return status === 503 ? 'Сервис временно недоступен. Попробуйте позже.' : 'Ошибка сервера. Попробуйте позже.'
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

        if (data.title && /[А-Яа-яЁё]/.test(data.title)) return data.title
    }

    if (status === 401) return 'Сессия истекла. Войдите в аккаунт снова.'
    if (status === 403) return 'Недостаточно прав для этого действия.'
    if (status === 413) return 'Файл превышает допустимый размер.'
    if (status === 429) return 'Слишком много запросов. Попробуйте позже.'
    return 'Не удалось выполнить запрос. Попробуйте снова.'
}


export function getApiFieldErrors(data) {
    const result = {}
    if (!data?.errors) return result
    const add = (key, message) => {
        const field = String(key || '').split('.').pop().toLowerCase()
        if (field && typeof message === 'string') result[field] = message
    }
    if (Array.isArray(data.errors)) data.errors.forEach(error => add(error.field || error.propertyName, error.message || error.errorMessage))
    else Object.entries(data.errors).forEach(([key, value]) => add(key, Array.isArray(value) ? value.join(' ') : value))
    return result
}

export function getClientErrorMessage(error, fallback) {
    if (error instanceof TypeError) return 'Не удалось связаться с сервером. Проверьте подключение.'
    return error?.message || fallback
}
