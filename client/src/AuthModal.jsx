
import { useState } from 'react'

const API_BASE_URL = (import.meta.env.VITE_API_URL || 'http://localhost:8080').replace(/\/+$/, '')
const API_URL = `${API_BASE_URL}/api/Auth`

const NAME_REGEX = /^[A-Za-zА-Яа-яЁё]+$/

function AuthModal({ onClose, onAuthenticated }) {
    const [mode, setMode] = useState('login')
    const [firstName, setFirstName] = useState('')
    const [lastName, setLastName] = useState('')
    const [email, setEmail] = useState('')
    const [phone, setPhone] = useState('')
    const [password, setPassword] = useState('')
    const [error, setError] = useState('')
    const [loading, setLoading] = useState(false)

    async function handleSubmit(event) {
        event.preventDefault()
        setError('')

        const isRegister = mode === 'register'

        // Проверка имени и фамилии перед регистрацией
        if (isRegister) {
            if (!NAME_REGEX.test(firstName.trim())) {
                setError(
                    'Имя должно содержать только русские или английские буквы.',
                )
                return
            }

            if (!NAME_REGEX.test(lastName.trim())) {
                setError(
                    'Фамилия должна содержать только русские или английские буквы.',
                )
                return
            }
        }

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

            const response = await fetch(
                `${API_URL}/${isRegister ? 'register' : 'login'}`,
                {
                    method: 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                    },
                    body: JSON.stringify(body),
                },
            )

            const data = await response.json()

            if (!response.ok) {
                throw new Error(
                    data.message ||
                    data.title ||
                    'Не удалось выполнить запрос.',
                )
            }

            const token = data.accessToken

            if (!token) {
                throw new Error('Сервер не вернул токен авторизации.')
            }

            localStorage.setItem('accessToken', token)

            const userResponse = await fetch(`${API_URL}/me`, {
                headers: {
                    Authorization: `Bearer ${token}`,
                },
            })

            if (!userResponse.ok) {
                throw new Error('Не удалось получить данные пользователя.')
            }

            const user = await userResponse.json()

            onAuthenticated(user)
            onClose()
        } catch (err) {
            setError(err.message || 'Произошла ошибка.')
            localStorage.removeItem('accessToken')
        } finally {
            setLoading(false)
        }
    }

    return (
        <div className="auth-overlay" onClick={onClose}>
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
                        className={mode === 'register' ? 'active' : ''}
                        onClick={() => {
                            setMode('register')
                            setError('')
                        }}
                    >
                        Регистрация
                    </button>
                </div>

                <form className="auth-form" onSubmit={handleSubmit}>
                    {mode === 'register' && (
                        <>
                            <label>
                                Имя
                                <input
                                    type="text"
                                    value={firstName}
                                    onChange={(e) => {
                                        setFirstName(e.target.value)
                                        setError('')
                                    }}
                                    maxLength={100}
                                    required
                                    placeholder="Ваше имя"
                                />
                            </label>

                            <label>
                                Фамилия
                                <input
                                    type="text"
                                    value={lastName}
                                    onChange={(e) => {
                                        setLastName(e.target.value)
                                        setError('')
                                    }}
                                    maxLength={100}
                                    required
                                    placeholder="Ваша фамилия"
                                />
                            </label>

                            <label>
                                Телефон <span>(необязательно)</span>
                                <input
                                    type="tel"
                                    value={phone}
                                    onChange={(e) => setPhone(e.target.value)}
                                    maxLength={20}
                                    placeholder="+375..."
                                />
                            </label>
                        </>
                    )}

                    <label>
                        Email
                        <input
                            type="email"
                            value={email}
                            onChange={(e) => setEmail(e.target.value)}
                            required
                            placeholder="example@mail.com"
                        />
                    </label>

                    <label>
                        Пароль
                        <input
                            type="password"
                            value={password}
                            onChange={(e) => setPassword(e.target.value)}
                            minLength={mode === 'register' ? 8 : undefined}
                            maxLength={100}
                            required
                            placeholder="Введите пароль"
                        />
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
