import { getClientErrorMessage } from './utils/apiErrors'

import { useRef, useState } from 'react'
import { getApiErrorMessage, getApiFieldErrors } from './api'

const API_BASE_URL = (import.meta.env.VITE_API_URL || 'http://localhost:8080').replace(/\/+$/, '')
const API_URL = `${API_BASE_URL}/api/Auth`

// Как в серверном валидаторе: буквы любых алфавитов, пробел и дефис.
const NAME_REGEX = /^[\p{L}\s-]+$/u

function AuthModal({ onClose, onAuthenticated }) {
    const [mode, setMode] = useState('login')
    const [firstName, setFirstName] = useState('')
    const [lastName, setLastName] = useState('')
    const [email, setEmail] = useState('')
    const [phone, setPhone] = useState('')
    const [password, setPassword] = useState('')
    const [error, setError] = useState('')
    const [loading, setLoading] = useState(false)
    const [fieldErrors, setFieldErrors] = useState({})
    const sending = useRef(false)

    async function handleSubmit(event) {
        event.preventDefault()
        if (sending.current) return
        setError('')
        setFieldErrors({})

        const isRegister = mode === 'register'

        const fields = {}
        if (!email.trim()) fields.email = 'Введите email.'
        else if (!/^[^@\s]+@gmail\.com$/i.test(email.trim())) fields.email = 'Разрешены только адреса Gmail.'
        if (!password) fields.password = 'Введите пароль.'
        else if (isRegister && password.length < 8) fields.password = 'Пароль должен содержать не менее 8 символов.'
        if (isRegister) {
            if (!firstName.trim()) fields.firstname = 'Введите имя.'
            else if (!NAME_REGEX.test(firstName.trim())) fields.firstname = 'Имя содержит недопустимые символы.'
            if (!lastName.trim()) fields.lastname = 'Введите фамилию.'
            else if (!NAME_REGEX.test(lastName.trim())) fields.lastname = 'Фамилия содержит недопустимые символы.'
            if (phone.trim() && !/^\+375(25|29|33|44)\d{7}$/.test(phone.trim())) fields.phone = 'Введите номер в формате +375291234567.'
        }
        if (Object.keys(fields).length) { setFieldErrors(fields); setError('Проверьте заполненные поля.'); return }
        sending.current = true
        setLoading(true)

        try {
            const body = isRegister
                ? {
                    firstName: firstName.trim(),
                    lastName: lastName.trim(),
                    email: email.trim(),
                    phone: phone.trim() || null,
                    password,
                }
                : {
                    email: email.trim(),
                    password,
                }

            let response

            try {
                response = await fetch(
                    `${API_URL}/${isRegister ? 'register' : 'login'}`,
                    {
                        method: 'POST',
                        headers: {
                            'Content-Type': 'application/json',
                        },
                        body: JSON.stringify(body),
                    },
                )
            } catch {
                throw new Error(
                    'Не удалось связаться с сервером. Проверьте подключение.',
                )
            }

            // Тело ошибки разбирается в любом формате API: { message },
            // { detail }, { errors: [...] } или { errors: { поле: [...] } }.
            const data = await response.json().catch(() => null)

            if (!response.ok) {
                const failure = new Error(getApiErrorMessage(data, response.status))
                failure.fields = getApiFieldErrors(data)
                if (isRegister && response.status === 409 && /email/i.test(failure.message)) failure.fields.email = failure.message
                throw failure
            }

            const token = data?.accessToken

            if (!token) {
                throw new Error('Сервер не вернул токен авторизации.')
            }

            localStorage.setItem('accessToken', token)

            let userResponse

            try {
                userResponse = await fetch(`${API_URL}/me`, {
                    headers: {
                        Authorization: `Bearer ${token}`,
                    },
                })
            } catch {
                throw new Error(
                    'Не удалось связаться с сервером. Проверьте подключение.',
                )
            }

            if (!userResponse.ok) {
                const userData = await userResponse.json().catch(() => null)

                throw new Error(
                    getApiErrorMessage(userData, userResponse.status) ||
                    'Не удалось получить данные пользователя.',
                )
            }

            const user = await userResponse.json()

            onAuthenticated(user)
            onClose()
        } catch (err) {
            setError(getClientErrorMessage(err, 'Произошла ошибка.'))
            setFieldErrors(err.fields || {})
            localStorage.removeItem('accessToken')
        } finally {
            sending.current = false
            setLoading(false)
        }
    }

    return (
        <div className="auth-overlay" onClick={() => { if (!loading) onClose() }}>
            <div
                className="auth-modal"
                onClick={(event) => event.stopPropagation()}
            >
                <button
                    className="auth-close"
                    type="button"
                    onClick={onClose}
                    aria-label="Закрыть"
                >
                    ×
                </button>

                <div className="auth-heading">
                    <span className="eyebrow">CinemaWebsite</span>
                    <h2>
                        {mode === 'login'
                            ? 'С возвращением!'
                            : 'Создать аккаунт'}
                    </h2>
                    <p>
                        {mode === 'login'
                            ? 'Войдите, чтобы продолжить.'
                            : 'Зарегистрируйтесь и откройте для себя больше возможностей.'}
                    </p>
                </div>

                <div className="auth-switch">
                    <button
                        type="button"
                        disabled={loading}
                        className={mode === 'login' ? 'active' : ''}
                        onClick={() => {
                            setMode('login')
                            setError('')
                        }}
                    >
                        Войти
                    </button>

                    <button
                        type="button"
                        disabled={loading}
                        className={mode === 'register' ? 'active' : ''}
                        onClick={() => {
                            setMode('register')
                            setError('')
                        }}
                    >
                        Регистрация
                    </button>
                </div>

                <form className="auth-form" onSubmit={handleSubmit} noValidate>
                    {mode === 'register' && (
                        <>
                            <label>
                                Имя
                                <input
                                    type="text"
                                    value={firstName} aria-invalid={Boolean(fieldErrors.firstname)} aria-describedby="auth-firstname-error"
                                    onChange={(e) => {
                                        setFirstName(e.target.value)
                                        setError('')
                                    }}
                                    maxLength={100}
                                    required
                                    placeholder="Ваше имя"
                                />
                                {fieldErrors.firstname && <span id="auth-firstname-error" className="field-error">{fieldErrors.firstname}</span>}
                            </label>

                            <label>
                                Фамилия
                                <input
                                    type="text"
                                    value={lastName} aria-invalid={Boolean(fieldErrors.lastname)} aria-describedby="auth-lastname-error"
                                    onChange={(e) => {
                                        setLastName(e.target.value)
                                        setError('')
                                    }}
                                    maxLength={100}
                                    required
                                    placeholder="Ваша фамилия"
                                />
                                {fieldErrors.lastname && <span id="auth-lastname-error" className="field-error">{fieldErrors.lastname}</span>}
                            </label>

                            <label>
                                Телефон <span>(необязательно)</span>
                                <input
                                    type="tel"
                                    value={phone} aria-invalid={Boolean(fieldErrors.phone)} aria-describedby="auth-phone-error"
                                    onChange={(e) => setPhone(e.target.value)}
                                    maxLength={20}
                                    placeholder="+375..."
                                />
                                {fieldErrors.phone && <span id="auth-phone-error" className="field-error">{fieldErrors.phone}</span>}
                            </label>
                        </>
                    )}

                    <label>
                        Email
                        <input
                            type="email"
                            value={email} aria-invalid={Boolean(fieldErrors.email)} aria-describedby="auth-email-error"
                            onChange={(e) => setEmail(e.target.value)}
                            required
                            placeholder="example@mail.com"
                        />
                                {fieldErrors.email && <span id="auth-email-error" className="field-error">{fieldErrors.email}</span>}
                    </label>

                    <label>
                        Пароль
                        <input
                            type="password"
                            value={password} aria-invalid={Boolean(fieldErrors.password)} aria-describedby="auth-password-error"
                            onChange={(e) => setPassword(e.target.value)}
                            minLength={mode === 'register' ? 8 : undefined}
                            maxLength={100}
                            required
                            placeholder="Введите пароль"
                        />
                                {fieldErrors.password && <span id="auth-password-error" className="field-error">{fieldErrors.password}</span>}
                    </label>

                    {error && (
                        <p className="auth-error" role="alert">
                            {error}
                        </p>
                    )}

                    <button
                        className="auth-submit"
                        type="submit"
                        disabled={loading}
                    >
                        {loading
                            ? 'Подождите...'
                            : mode === 'login'
                                ? 'Войти'
                                : 'Зарегистрироваться'}
                    </button>
                </form>
            </div>
        </div>
    )
}

export default AuthModal
