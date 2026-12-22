export function validateMovieForm(movie, editing) {
    const errors = {}
    if (!movie.title?.trim()) errors.title = 'Введите название фильма.'
    if (!Number.isInteger(Number(movie.durationMin)) || Number(movie.durationMin) < 1) errors.durationmin = 'Укажите длительность в целых минутах.'
    if (movie.releaseYear && (!Number.isInteger(Number(movie.releaseYear)) || Number(movie.releaseYear) < 1888 || Number(movie.releaseYear) > 2100)) errors.releaseyear = 'Год выпуска должен быть от 1888 до 2100.'
    if (!movie.rentalStart) errors.rentalstart = 'Укажите дату начала проката.'
    if (!movie.rentalEnd) errors.rentalend = 'Укажите дату окончания проката.'
    else if (movie.rentalStart && movie.rentalEnd < movie.rentalStart) errors.rentalend = 'Дата окончания проката не может быть раньше даты начала проката.'
    if (!editing && !movie.posterFile) errors.poster = 'Выберите постер фильма.'
    return errors
}

export function appendMovieFiles(formData, movie) {
    // Отсутствие нового файла означает сохранение прежнего, а не его удаление.
    if (movie.posterFile) formData.append('poster', movie.posterFile)
    if (movie.trailerFile) formData.append('trailer', movie.trailerFile)
}
