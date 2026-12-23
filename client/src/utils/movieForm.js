export const imageAccept = '.jpg,.jpeg,.png,.webp'
export const imageHint = 'JPG, JPEG, PNG или WebP · до 10 МБ'
export const videoAccept = '.mp4,.webm'
export const videoHint = 'MP4 или WebM · до 500 МБ'

const mediaTypes = {
    jpg: 'image/jpeg', jpeg: 'image/jpeg', png: 'image/png',
    webp: 'image/webp', mp4: 'video/mp4', webm: 'video/webm',
}

export function validateMediaFile(file, kind) {
    if (!file) return ''
    const video = kind === 'trailer'
    const mime = mediaTypes[file.name.split('.').pop()?.toLowerCase()]
    if (!mime || mime !== file.type || mime.startsWith('video/') !== video)
        return video ? 'Выберите видео в формате MP4 или WebM.' : 'Выберите изображение в формате JPG, JPEG, PNG или WebP.'
    if (file.size === 0) return 'Файл пуст. Выберите другой файл.'
    const limit = video ? 500 : 10
    return file.size > limit * 1024 * 1024 ? `Размер файла не должен превышать ${limit} МБ.` : ''
}

export function validateMovieForm(movie, editing) {
    const errors = {}
    if (!movie.title?.trim()) errors.title = 'Введите название фильма.'
    if (!Number.isInteger(Number(movie.durationMin)) || Number(movie.durationMin) < 1) errors.durationmin = 'Укажите длительность в целых минутах.'
    if (movie.releaseYear && (!Number.isInteger(Number(movie.releaseYear)) || Number(movie.releaseYear) < 1888 || Number(movie.releaseYear) > 2100)) errors.releaseyear = 'Год выпуска должен быть от 1888 до 2100.'
    if (!movie.rentalStart) errors.rentalstart = 'Укажите дату начала проката.'
    if (!movie.rentalEnd) errors.rentalend = 'Укажите дату окончания проката.'
    else if (movie.rentalStart && movie.rentalEnd < movie.rentalStart) errors.rentalend = 'Дата окончания проката не может быть раньше даты начала проката.'
    if (!editing && !movie.posterFile) errors.poster = 'Выберите постер фильма.'
    for (const kind of ['poster', 'still', 'trailer']) {
        const error = validateMediaFile(movie[kind + 'File'], kind)
        if (error) errors[kind] = error
    }
    return errors
}

export function appendMovieFiles(formData, movie) {
    // Отсутствие нового файла означает сохранение прежнего, а не его удаление.
    if (movie.posterFile) formData.append('poster', movie.posterFile)
    if (movie.trailerFile) formData.append('trailer', movie.trailerFile)
}
