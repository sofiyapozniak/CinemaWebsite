// Окна могут быть открыты одно над другим (фильм → схема зала), поэтому
// прокрутка страницы возвращается только когда закрывается последнее из них.
let locks = 0

function lockBodyScroll() {
    locks += 1
    document.body.style.overflow = 'hidden'

    return () => {
        locks -= 1

        if (locks === 0) document.body.style.overflow = ''
    }
}

export default lockBodyScroll
