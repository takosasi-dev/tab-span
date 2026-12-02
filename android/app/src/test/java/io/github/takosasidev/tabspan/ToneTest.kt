// 状態の見せ方(toneOf)の単体テスト。busy でも断りの文を出したままつなぎ直すことがあるので、文で決まることを確かめる。
package io.github.takosasidev.tabspan

import org.junit.Assert.assertEquals
import org.junit.Test

class ToneTest {
    @Test
    fun idleWhenNothingIsHappening() {
        assertEquals(Tone.IDLE, toneOf(UiState()))
    }

    @Test
    fun busyWhileTryingRoutes() {
        assertEquals(Tone.BUSY, toneOf(UiState(busy = true)))
        assertEquals(Tone.BUSY, toneOf(UiState(busy = true, message = UiText(R.string.status_route_usb))))
        assertEquals(Tone.BUSY, toneOf(UiState(busy = true, message = UiText(R.string.status_reconnecting, 3))))
        assertEquals(Tone.BUSY, toneOf(UiState(screen = Screen.PAIRING, busy = true, message = UiText(R.string.pair_searching))))
    }

    @Test
    fun problemEvenWhileStillRetrying() {
        assertEquals(Tone.PROBLEM, toneOf(UiState(busy = true, message = UiText(R.string.reason_busy))))
        assertEquals(Tone.PROBLEM, toneOf(UiState(message = UiText(R.string.status_not_found))))
        assertEquals(Tone.PROBLEM, toneOf(UiState(screen = Screen.PAIRING, message = UiText(R.string.pair_denied))))
    }

    @Test
    fun pairingDoneIsSuccess() {
        assertEquals(Tone.OK, toneOf(UiState(screen = Screen.PAIRING, message = UiText(R.string.pair_done, "PC"))))
    }
}
