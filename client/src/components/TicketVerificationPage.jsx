import { useEffect, useState } from 'react'
import { api } from '../api'
import './TicketVerificationPage.css'

function getResultState(result) {
    if (result.valid) return 'valid'
    if (/\u0432\u043e\u0437\u0432\u0440\u0430\u0449\u0451\u043d/i.test(result.message ?? '')) return 'refunded'
    if (/\u043d\u0435 \u043d\u0430\u0439\u0434\u0435\u043d/i.test(result.message ?? '')) return 'not-found'
    return 'invalid'
}

function TicketVerificationPage({ number, code }) {
    const [state, setState] = useState('loading')
    const [result, setResult] = useState(null)
    const [error, setError] = useState('')

    useEffect(() => {
        let active = true

        async function verify() {
            setState('loading')
            setResult(null)
            setError('')

            try {
                const data = await api.verifyTicket(number, code)
                if (!active) return
                setResult(data)
                setState(getResultState(data))
            } catch (err) {
                if (!active) return
                setError(err.message || '\u041d\u0435 \u0443\u0434\u0430\u043b\u043e\u0441\u044c \u043f\u0440\u043e\u0432\u0435\u0440\u0438\u0442\u044c \u0431\u0438\u043b\u0435\u0442.')
                setState('error')
            }
        }

        verify()

        return () => {
            active = false
        }
    }, [number, code])

    const titles = {
        valid: '\u0411\u0438\u043b\u0435\u0442 \u0434\u0435\u0439\u0441\u0442\u0432\u0438\u0442\u0435\u043b\u0435\u043d',
        refunded: '\u0411\u0438\u043b\u0435\u0442 \u0432\u043e\u0437\u0432\u0440\u0430\u0449\u0451\u043d',
        'not-found': '\u0411\u0438\u043b\u0435\u0442 \u043d\u0435 \u043d\u0430\u0439\u0434\u0435\u043d',
        invalid: '\u0411\u0438\u043b\u0435\u0442 \u043d\u0435\u0434\u0435\u0439\u0441\u0442\u0432\u0438\u0442\u0435\u043b\u0435\u043d',
        error: '\u041d\u0435 \u0443\u0434\u0430\u043b\u043e\u0441\u044c \u043f\u0440\u043e\u0432\u0435\u0440\u0438\u0442\u044c \u0431\u0438\u043b\u0435\u0442',
        loading: '\u041f\u0440\u043e\u0432\u0435\u0440\u044f\u0435\u043c \u0431\u0438\u043b\u0435\u0442...',
    }

    return (
        <main className="ticket-verification-page">
            <section className={`ticket-verification-card ${state}`}>
                <span className="profile-eyebrow">CinemaWebsite</span>
                <h1>{titles[state]}</h1>
                {state === 'loading' && <p>{'\u041f\u043e\u0436\u0430\u043b\u0443\u0439\u0441\u0442\u0430, \u043f\u043e\u0434\u043e\u0436\u0434\u0438\u0442\u0435.'}</p>}
                {state === 'error' && <p role="alert">{error}</p>}
                {result && (
                    <>
                        <p className="ticket-verification-message">{result.message}</p>
                        {state !== 'not-found' && (
                            <dl className="ticket-verification-details">
                                <div><dt>{'\u041d\u043e\u043c\u0435\u0440 \u0431\u0438\u043b\u0435\u0442\u0430'}</dt><dd>{result.number}</dd></div>
                                <div><dt>{'\u0424\u0438\u043b\u044c\u043c'}</dt><dd>{result.movieTitle}</dd></div>
                                <div>
                                    <dt>{'\u0421\u0435\u0430\u043d\u0441'}</dt>
                                    <dd>{new Date(result.startTime).toLocaleString('ru-RU')}</dd>
                                </div>
                                <div><dt>{'\u041a\u0438\u043d\u043e\u0442\u0435\u0430\u0442\u0440'}</dt><dd>{result.cinemaName}</dd></div>
                                <div><dt>{'\u0410\u0434\u0440\u0435\u0441'}</dt><dd>{result.cinemaAddress}</dd></div>
                                <div><dt>{'\u0417\u0430\u043b \u0438 \u043c\u0435\u0441\u0442\u043e'}</dt><dd>
                                    {result.hallName}, {'\u0440\u044f\u0434'} {result.rowNumber}, {'\u043c\u0435\u0441\u0442\u043e'} {result.seatNumber}
                                </dd></div>
                                <div><dt>{'\u0422\u0438\u043f \u043c\u0435\u0441\u0442\u0430'}</dt><dd>{result.seatTypeName}</dd></div>
                            </dl>
                        )}
                    </>
                )}
                <a className="ticket-verification-home" href="/">{'\u041d\u0430 \u0433\u043b\u0430\u0432\u043d\u0443\u044e'}</a>
            </section>
        </main>
    )
}

export default TicketVerificationPage
