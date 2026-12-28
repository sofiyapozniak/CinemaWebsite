import { useEffect, useRef, useState } from 'react'
import auditorium from '../assets/cinema-auditorium.jpg'
import lobby from '../assets/cinema-lobby.jpg'
import screen from '../assets/cinema-screen.jpg'
import cinemaBar from '../assets/cinema-bar.jpg'
import cinemaRows from '../assets/cinema-rows.jpg'

const banners = [
    { title: 'Вечер на большом экране', description: 'От первого кадра до титров. Найдите фильм для своего киновечера.', image: auditorium, position: 'center 57%' },
    { title: 'Время для премьеры', description: 'Смотрите трейлеры новинок и выбирайте удобный сеанс.', image: screen, position: 'center 56%' },
    { title: 'Кино, которое сближает', description: 'Позовите друзей, выберите места рядом и разделите впечатления.', image: lobby, position: 'center 38%' },
    { title: 'Зал затихает. История оживает', description: 'Отложите телефон и дайте большому экрану увлечь вас.', image: cinemaRows, position: 'center 61%' },
    { title: 'Планы на вечер?', description: 'Загляните в афишу и найдите историю под своё настроение.', image: cinemaBar, position: 'center 38%' },
]

const photos = [
    { src: cinemaRows, alt: 'Экран и ряды кресел в синем свете' },
    { src: lobby, alt: 'Кинопостеры на стенах фойе' },
    { src: cinemaBar, alt: 'Кинобар с подсвеченными витринами' },
    { src: screen, alt: 'Большой экран в тёмном зале' },
    { src: auditorium, alt: 'Кресла в кинозале' },
]

export function HomeBanner() {
    const [active, setActive] = useState(0)
    const [hovered, setHovered] = useState(false)
    const [focused, setFocused] = useState(false)
    const [paused, setPaused] = useState(false)
    const [reducedMotion, setReducedMotion] = useState(() => window.matchMedia('(prefers-reduced-motion: reduce)').matches)
    const [manualSelection, setManualSelection] = useState(0)

    useEffect(() => {
        const query = window.matchMedia('(prefers-reduced-motion: reduce)')
        const update = event => setReducedMotion(event.matches)
        query.addEventListener('change', update)
        return () => query.removeEventListener('change', update)
    }, [])

    const running = !hovered && !focused && !paused && !reducedMotion
    useEffect(() => {
        if (!running) return
        const timer = window.setTimeout(() => setActive(index => (index + 1) % banners.length), 2800)
        return () => window.clearTimeout(timer)
    }, [active, manualSelection, running])

    const select = index => {
        setActive((index + banners.length) % banners.length)
        setManualSelection(selection => selection + 1)
    }

    return (
        <section className="hero" aria-label="Баннеры афиши"
            onMouseEnter={() => setHovered(true)} onMouseLeave={() => setHovered(false)}
            onFocus={event => { if (event.target.matches(':focus-visible')) setFocused(true) }}
            onBlur={event => { if (!event.currentTarget.contains(event.relatedTarget)) setFocused(false) }}>
            {banners.map((banner, index) => (
                <div key={banner.image} aria-hidden="true" className={`hero-background${index === active ? ' is-active' : ''}`}
                    style={{ '--hero-image': `url("${banner.image}")`, '--hero-position': banner.position }} />
            ))}
            <div className="hero-content">
                <div key={active} className="hero-slide-copy" aria-live={running ? 'off' : 'polite'}>
                    <h1>{banners[active].title}</h1>
                    <p>{banners[active].description}</p>
                </div>
                <a href="#afisha" className="hero-button">Смотреть афишу <span aria-hidden="true">→</span></a>
            </div>
            <div className="banner-controls" role="group" aria-label="Управление баннерами">
                <button type="button" className="banner-arrow" onClick={() => select(active - 1)} aria-label="Предыдущий баннер">‹</button>
                <div className="banner-dots">
                    {banners.map((banner, index) => (
                        <button key={banner.title} type="button" className={index === active ? 'active' : ''}
                            aria-label={`Баннер ${index + 1}: ${banner.title}`} aria-current={index === active ? 'true' : undefined}
                            onClick={() => select(index)} />
                    ))}
                </div>
                <button type="button" className="banner-arrow" onClick={() => select(active + 1)} aria-label="Следующий баннер">›</button>
                {!reducedMotion && <button type="button" className="banner-arrow banner-autoplay"
                    aria-label={paused ? 'Включить автопрокрутку' : 'Приостановить автопрокрутку'} onClick={() => setPaused(value => !value)}>
                    <span aria-hidden="true">{paused ? '▶' : 'Ⅱ'}</span>
                </button>}
            </div>
        </section>
    )
}

export function AboutCinema() {
    const gallery = useRef(null)

    function movePhotos(direction) {
        const list = gallery.current
        const step = list.children[1].offsetLeft - list.children[0].offsetLeft
        const end = list.scrollWidth - list.clientWidth
        const atEdge = direction < 0 ? list.scrollLeft <= 2 : list.scrollLeft >= end - 2
        list.scrollTo({ left: atEdge ? (direction < 0 ? end : 0) : list.scrollLeft + step * direction })
    }

    return (
        <section className="about-section" id="about" aria-labelledby="about-title">
            <div className="about-copy">
                <h2 id="about-title">О нас<span aria-hidden="true">.</span></h2>
                <p>SoCinema — место, где свет в зале гаснет, а история становится ближе. Здесь можно рассмеяться вместе с незнакомцами, замереть на полуслове или выйти после титров и ещё долго обсуждать финал. Приходите за тем чувством, когда целый зал на пару часов живёт одной историей.</p>
            </div>
            <div className="about-gallery">
                <div className="about-gallery-controls" role="group" aria-label="Управление фотогалереей">
                    <button className="carousel-arrow" type="button" aria-controls="about-photos" aria-label="Предыдущая фотография" onClick={() => movePhotos(-1)}>‹</button>
                    <button className="carousel-arrow" type="button" aria-controls="about-photos" aria-label="Следующая фотография" onClick={() => movePhotos(1)}>›</button>
                </div>
                <ul className="about-photos" id="about-photos" ref={gallery} tabIndex={0} aria-label="Фотогалерея SoCinema">
                    {photos.map(photo => <li key={photo.src}><img src={photo.src} alt={photo.alt} loading="lazy" decoding="async" /></li>)}
                </ul>
            </div>
        </section>
    )
}
