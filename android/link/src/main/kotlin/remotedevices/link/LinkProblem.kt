package remotedevices.link

/** Por qué no se pudo conectar o emparejar. El orden es el del protocolo: viaja como un número. */
enum class LinkProblem {
    /** No responde nadie en esa dirección, o la red se cortó. */
    UNREACHABLE,

    /** Lo que hay al otro lado no habla este protocolo o mandó algo mal formado. */
    PROTOCOL,

    /** Los dos programas son de versiones que no se entienden. */
    VERSION,

    /** El otro equipo no reconoce a este: hay que emparejarlos. */
    NOT_PAIRED,

    /** No es el equipo que se emparejó, aunque responda en la misma dirección. */
    WRONG_MACHINE,

    /** El otro equipo no está mostrando un código. */
    PAIRING_CLOSED,

    /** El código no es el que muestra el otro equipo. */
    WRONG_CODE,

    /** El otro equipo ya atiende a alguien. */
    BUSY,

    /** El otro equipo no pudo mostrar su aviso y por eso no deja entrar. */
    NO_NOTICE,

    /** Se cortó la conexión. */
    CLOSED,
}

class LinkException(val problem: LinkProblem, message: String, cause: Throwable? = null) : Exception(message, cause)
