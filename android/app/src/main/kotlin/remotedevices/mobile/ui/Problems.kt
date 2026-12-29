package remotedevices.mobile.ui

import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import remotedevices.link.messages.InputState
import remotedevices.link.messages.ScreenState
import remotedevices.mobile.R
import java.security.GeneralSecurityException
import java.security.ProviderException

/** Qué decirle a la persona de un fallo al conectar o emparejar. */
fun explain(error: Throwable): Int = when (error) {
    is LinkException -> explain(error.problem)
    is GeneralSecurityException, is ProviderException -> R.string.problem_key
    else -> R.string.problem_closed
}

private fun explain(problem: LinkProblem): Int = when (problem) {
    LinkProblem.UNREACHABLE -> R.string.problem_unreachable
    LinkProblem.PROTOCOL -> R.string.problem_protocol
    LinkProblem.VERSION -> R.string.problem_version
    LinkProblem.NOT_PAIRED -> R.string.problem_not_paired
    LinkProblem.WRONG_MACHINE -> R.string.problem_wrong_machine
    LinkProblem.PAIRING_CLOSED -> R.string.problem_pairing_closed
    LinkProblem.WRONG_CODE -> R.string.problem_wrong_code
    LinkProblem.BUSY -> R.string.problem_busy
    LinkProblem.NO_NOTICE -> R.string.problem_no_notice
    LinkProblem.CLOSED -> R.string.problem_closed
}

/** Por qué no hay imagen, o nada si la hay. */
fun explain(state: ScreenState): Int? = when (state) {
    ScreenState.SHOWING -> null
    ScreenState.ASKING_PERMISSION -> R.string.screen_asking
    ScreenState.PROTECTED -> R.string.screen_protected
    ScreenState.DENIED -> R.string.screen_denied
    ScreenState.FAILED -> R.string.screen_failed
}

/** Por qué el PC no hace caso al ratón o al teclado, o nada si lo hace. */
fun explain(state: InputState): Int? = when (state) {
    InputState.READY -> null
    InputState.ELEVATED -> R.string.input_elevated
    InputState.REFUSED -> R.string.input_refused
    InputState.VIEW_ONLY -> R.string.input_view_only
}
