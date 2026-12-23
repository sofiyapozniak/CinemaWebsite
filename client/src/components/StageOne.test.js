import { Buffer } from 'node:buffer'
import test from 'node:test'
import assert from 'node:assert/strict'
import { build } from 'vite'
import react from '@vitejs/plugin-react'
import { createRequire } from 'node:module'
import { pathToFileURL } from 'node:url'
import { createElement } from 'react'
import { renderToStaticMarkup } from 'react-dom/server'

// Собираем настоящие компоненты в памяти. Сервер, браузер и внешние API не запускаются.
const require = createRequire(import.meta.url)
const output = await build({
    configFile: false, logLevel: 'silent',
    plugins: [react(), {
        name: 'stage-one-test-entry',
        resolveId(id) { if (id === 'virtual:stage-one') return id },
        load(id) { if (id === 'virtual:stage-one') return `
            export { default as MoviePage } from '/src/components/MoviePage.jsx';
            export { MediaPreview } from '/src/components/MovieDocuments.jsx';
            export { MovieForm } from '/src/App.jsx';
            export { PurchaseReturnNotice } from '/src/components/Profile.jsx';
            export { default as TicketDetailsModal } from '/src/components/TicketDetailsModal.jsx';
        ` },
    }],
    build: { ssr: true, write: false, rollupOptions: { input: 'virtual:stage-one', output: { codeSplitting: false } } },
})
const code = output.output.find(item => item.type === 'chunk').code.replace(/from (["'])(react[^"']*)\1/g,
    (_, quote, name) => `from ${quote}${pathToFileURL(require.resolve(name)).href}${quote}`)
const components = await import(`data:text/javascript;base64,${Buffer.from(code).toString('base64')}`)

test('возвращённый билет действительно не рендерит PDF/QR', () => {
    const html = renderToStaticMarkup(createElement(components.TicketDetailsModal, {
        ticket: { id: 1, status: 'refunded', number: '1', canRefund: false }, getMediaUrl: value => value,
    }))
    assert.match(html, /Билет возвращён/)
    assert.doesNotMatch(html, /Скачать PDF|ticket-qr-container|ticket-qr-image|Отправить на email/)
})
test('действующий билет сохраняет действия PDF/QR', () => {
    const html = renderToStaticMarkup(createElement(components.TicketDetailsModal, {
        ticket: { id: 1, status: 'active', number: '1' }, getMediaUrl: value => value,
    }))
    assert.match(html, /Скачать PDF/)
    assert.match(html, /ticket-qr-container/)
})
test('возврат к покупке — видимое действие с объяснением срока', () => {
    const html = renderToStaticMarkup(createElement(components.PurchaseReturnNotice, { onResume: () => {} }))
    assert.match(html, /Продолжить покупку/)
    assert.match(html, /Таймер не продлевается/)
})
test('форма редактирования не требует постер и показывает ошибку даты возле поля', () => {
    const html = renderToStaticMarkup(createElement(components.MovieForm, {
        movieForm: { title: 'Фильм', posterUrl: '/poster.png' }, fieldErrors: { rentalend: 'Ошибка диапазона дат' }, isEditing: true,
        updateMovieField: () => {}, handleMovieSubmit: () => {},
    }))
    const input = html.match(/<input[^>]*name="posterFile"[^>]*>/)?.[0]
    assert.ok(input)
    assert.doesNotMatch(input, /required/)
    assert.match(html, /Ошибка диапазона дат/)
    assert.match(html, /Заменить постер/)
    assert.match(html, /JPG, JPEG, PNG или WebP · до 10 МБ/)
})

test('страница фильма и маршрут расписания отображают разные действия', () => {
    const props = { movie: { id: 7, title: 'Кино', trailerUrl: '/media/7.mp4' }, getMediaUrl: value => value }
    const detail = renderToStaticMarkup(createElement(components.MoviePage, props))
    assert.ok(detail.includes('href="/movies/7/sessions"'))
    assert.match(detail, /<video[^>]*src="[^"]*7.mp4"/)
    assert.doesNotMatch(detail, /Загружаем сеансы/)
    const schedule = renderToStaticMarkup(createElement(components.MoviePage, { ...props, movie: { ...props.movie, sessionsView: true } }))
    assert.match(schedule, /Выбор сеанса/)
    assert.doesNotMatch(schedule, /<video/)
})

test('предпросмотр показывает сохранённый постер и видео с именем файла', () => {
    for (const [kind, tag] of [['poster', 'img'], ['trailer', 'video']]) {
        const html = renderToStaticMarkup(createElement(components.MediaPreview, { kind, url: '/api/documents/3/content', name: 'movie-file' }))
        assert.ok(html.includes('<' + tag))
        assert.ok(html.includes('/api/documents/3/content'))
        assert.ok(html.includes('movie-file'))
    }
})

test('страница показывает защищённый YouTube-плеер рядом с файловым трейлером', () => {
    const props = { movie: { id: 1, title: 'Кино', youtubeTrailerId: 'JOKfYCEn1j0', trailerUrl: '/media/1.mp4' }, getMediaUrl: value => value }
    const html = renderToStaticMarkup(createElement(components.MoviePage, props))
    assert.ok(html.includes('src="https://www.youtube.com/embed/JOKfYCEn1j0"'))
    assert.ok(html.includes('https://www.youtube.com/watch?v=JOKfYCEn1j0'))
    assert.match(html, /<video[^>]*1.mp4/)
    const invalid = { ...props.movie, youtubeTrailerId: 'https://other.example' }
    assert.doesNotMatch(renderToStaticMarkup(createElement(components.MoviePage, { ...props, movie: invalid })), /<iframe/)
})
