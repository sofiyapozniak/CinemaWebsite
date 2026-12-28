import test from 'node:test'
import assert from 'node:assert/strict'
import { getApiErrorMessage, getApiFieldErrors, getClientErrorMessage } from './apiErrors.js'

test('Registration validation array is readable and maps to fields', () => {
    const data = { errors: [{ field: 'Email', message: 'Введите email.' }, { field: 'Password', message: 'Короткий пароль.' }] }
    assert.equal(getApiErrorMessage(data, 400), 'Введите email. Короткий пароль.')
    assert.deepEqual(getApiFieldErrors(data), { email: 'Введите email.', password: 'Короткий пароль.' })
})
test('Model binding dictionary maps to fields', () => {
    assert.deepEqual(getApiFieldErrors({ errors: { Rating: ['Укажите оценку.'] } }), { rating: 'Укажите оценку.' })
})
test('Problem details and duplicate email retain their explanation', () => {
    assert.equal(getApiErrorMessage({ detail: 'Email уже зарегистрирован.' }, 409), 'Email уже зарегистрирован.')
})
test('Internal details never reach the user on server failure', () => {
    assert.equal(getApiErrorMessage({ detail: 'SELECT password_hash FROM users; stack trace' }, 500), 'Ошибка сервера. Попробуйте позже.')
})
test('Storage outage and malformed responses have readable fallback', () => {
    assert.match(getApiErrorMessage(null, 503), /временно недоступен/)
    assert.equal(getApiErrorMessage(null, 400), 'Не удалось выполнить запрос. Попробуйте снова.')
    assert.deepEqual(getApiFieldErrors(null), {})
})

test('Authentication, access and network failures have Russian messages', () => {
    assert.match(getApiErrorMessage(null, 401), /Войдите/)
    assert.match(getApiErrorMessage(null, 403), /прав/)
    assert.match(getApiErrorMessage(null, 413), /размер/)
    assert.match(getClientErrorMessage(new TypeError('Failed to fetch')), /Проверьте подключение/)
})
