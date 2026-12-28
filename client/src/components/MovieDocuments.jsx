import { getClientErrorMessage } from '../utils/apiErrors'
import { getApiErrorMessage } from '../api'
import { useEffect, useRef, useState } from 'react'
import { imageAccept, imageHint, validateMediaFile } from '../utils/movieForm'

const api = (import.meta.env.VITE_API_URL || 'http://localhost:8080').replace(/\/+$/, '')

export function MediaPreview({ kind, file, url, name }) {
    const ref = useRef(null)
    useEffect(() => {
        if (!file || !ref.current) return
        const local = URL.createObjectURL(file)
        ref.current.src = local
        return () => URL.revokeObjectURL(local)
    }, [file, url])
    if (!file && !url) return null
    return <span className="media-preview">
        {kind === 'trailer' ? <video key={file ? 'file' : url} ref={ref} controls playsInline preload="metadata" src={file ? undefined : url} /> :
            <img key={file ? 'file' : url} ref={ref} src={file ? undefined : url} alt={file?.name || name || 'Предпросмотр'} />}
        <small>{file?.name || name}</small>
    </span>
}

export default function MovieDocuments({ movieId, editable = false, onChanged, youtubeId, legacyTrailer, renderMedia }) {
    const [documents, setDocuments] = useState([])
    const [error, setError] = useState('')
    const [message, setMessage] = useState('')
    const [busy, setBusy] = useState(false)
    const [selectedFile, setSelectedFile] = useState(null)
    const [expanded, setExpanded] = useState(null)
    const dialog = useRef(null)
    useEffect(() => { if (expanded) dialog.current?.showModal() }, [expanded])
    const changing = useRef(false)

    useEffect(() => {
        if (!movieId) return
        const controller = new AbortController()
        fetch(`${api}/api/documents/movie/${movieId}`, { signal: controller.signal, cache: 'no-store' })
            .then(async response => {
                if (!response.ok) throw new Error('Не удалось загрузить файлы фильма.')
                setDocuments(await response.json())
            })
            .catch(error => { if (error.name !== 'AbortError') setError(getClientErrorMessage(error, 'Не удалось обработать файл.')) })
        return () => controller.abort()
    }, [movieId])

    async function change(url, options, success) {
        if (changing.current) return
        changing.current = true
        setBusy(true)
        setError('')
        setMessage('')
        try {
            const response = await fetch(url, {
                ...options,
                headers: { Authorization: `Bearer ${localStorage.getItem('accessToken') || ''}` },
            })
            if (!response.ok) {
                const body = await response.json().catch(() => ({}))
                throw new Error(getApiErrorMessage(body, response.status))
            }
            try {
                const refreshed = await fetch(`${api}/api/documents/movie/${movieId}`, { cache: 'no-store' })
                if (!refreshed.ok) throw new Error()
                setDocuments(await refreshed.json())
                const catalogRefreshed = await onChanged?.()
                setMessage(catalogRefreshed === false ? success + ' Обновите страницу, чтобы увидеть изменения в каталоге.' : success)
            } catch {
                setMessage(success + ' Обновите страницу, чтобы увидеть изменения.')
            }
            return true
        } catch (error) {
            setError(getClientErrorMessage(error, 'Не удалось обработать файл.'))
        } finally {
            changing.current = false
            setBusy(false)
        }
    }

    async function upload() {
        const file = selectedFile
        if (!file) return
        const body = new FormData()
        body.append('file', file)
        body.append('documentType', 'still')
        if (await change(`${api}/api/documents/movie/${movieId}`, { method: 'POST', body }, 'Кадр загружен.')) setSelectedFile(null)
    }

    function selectStill(event) {
        const file = event.target.files[0]
        event.target.value = ''
        if (!file) return
        const validationError = validateMediaFile(file, 'still')
        setError(validationError)
        setMessage('')
        setSelectedFile(validationError ? null : file)
    }

    function removeDocument(document) {
        if (window.confirm(`Удалить файл «${document.originalFileName}» из хранилища?`))
            change(api + '/api/documents/' + document.id, { method: 'DELETE' }, 'Файл удалён.')
    }

    const visible = documents.filter(document => document.documentType === 'still')
    const trailers = documents.filter(doc => doc.documentType === 'trailer')
    const trailer = trailers.find(doc => doc.isPrimary) ?? trailers.at(-1)
    const source = trailer ? api + trailer.url : legacyTrailer
    const hasYoutube = typeof youtubeId === 'string' && /^[A-Za-z0-9_-]{11}$/.test(youtubeId)
    if (!editable && !hasYoutube && !source && !visible.length && !error) return null
    return (
        <section className="movie-documents">
            {renderMedia?.(documents)}
            {!editable && hasYoutube && <section>
                <h2>Трейлер на YouTube</h2>
                <iframe title="Трейлер фильма на YouTube" loading="lazy"
                    style={{ width: '100%', aspectRatio: '16 / 9', border: 0 }}
                    src={`https://www.youtube.com/embed/${youtubeId}`}
                    referrerPolicy="strict-origin-when-cross-origin" allow="encrypted-media; fullscreen; picture-in-picture" allowFullScreen />
                <p>Если встроенный плеер недоступен, <a href={`https://www.youtube.com/watch?v=${youtubeId}`} target="_blank" rel="noopener noreferrer">откройте трейлер на YouTube</a>.</p>
            </section>}
            {!editable && source && <><h2>Трейлер</h2>
                <video key={source} className="movie-page-trailer" src={source} controls playsInline preload="metadata"
                    onError={() => setError('Не удалось воспроизвести трейлер. Проверьте подключение и формат видео.')} />
            </>}
            {(movieId && editable || visible.length > 0) ? <h3>Кадры из фильма</h3> : null}
            {error && <p role="alert" className="admin-error">{error}</p>}
            {message && <p role="status" className="admin-success">{message}</p>}
            {editable && movieId && <label>Кадр для галереи
                <input type="file" accept={imageAccept} disabled={busy} onChange={selectStill} />
                <small className="admin-media-hint">{imageHint} · лучше горизонтальный кадр 16:9</small>
            </label>}
            {editable && selectedFile && <div className="admin-media-selection"><MediaPreview kind="still" file={selectedFile} />
                <div className="admin-movie-actions">
                    <button className="admin-primary-button" type="button" disabled={busy} onClick={upload}>{busy ? 'Загрузка…' : 'Загрузить кадр'}</button>
                    <button className="admin-secondary-button" type="button" disabled={busy} onClick={() => setSelectedFile(null)}>Сбросить выбор</button>
                </div>
            </div>}
            {editable && movieId && !visible.length && <p className="admin-media-hint">Кадров пока нет.</p>}
            <div className="movie-stills">
                {visible.map(document => <figure key={document.id}>
                    {document.documentType !== 'trailer' && <button type="button" className="still-open" onClick={() => setExpanded(document)}><img src={`${api}${document.url}`} alt={document.originalFileName} loading="lazy" onError={() => setError('Не удалось загрузить изображение фильма.')} /></button>}
                    {editable && <figcaption>{document.originalFileName}
                        <button className="admin-danger-button" type="button" disabled={busy} onClick={() => removeDocument(document)}>Удалить кадр</button>
                    </figcaption>}
                </figure>)}
            </div>
            {editable && documents.some(d => d.documentType !== 'still') && <details>
                <summary>Файлы постеров и трейлеров</summary>
                {documents.filter(d => d.documentType !== 'still').map(d => <p key={d.id} className="admin-media-file">
                    <a href={api + d.url} target="_blank" rel="noopener noreferrer">{d.originalFileName}</a>
                    {d.isPrimary && <small>Основной файл</small>}
                    <button className="admin-danger-button" type="button" disabled={busy} onClick={() => removeDocument(d)}>Удалить файл</button>
                </p>)}
            </details>}
            {expanded && <dialog className="still-dialog" ref={dialog} onClose={() => setExpanded(null)}>
                <button type="button" onClick={() => dialog.current.close()}>Закрыть</button>
                <img src={api + expanded.url} alt={expanded.originalFileName} />
            </dialog>}
        </section>
    )
}
