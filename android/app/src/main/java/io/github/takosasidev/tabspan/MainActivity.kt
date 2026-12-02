// 端末側の画面: ホーム・ペアリング・映像(下から出るメニュー)と設定(SettingsScreen.kt)。Compose、固定の暗い配色(Theme.kt)。
// 接続の状態は Connector が持つ。映像の画面の間だけ、画面を点けたままにし、ステータスバーとナビゲーションバーを隠す(FR-20)。
// 起動画面: マニフェストで起動用のテーマ(地の色+中央のロゴ)を当て、onCreate で普段のテーマに戻す
// (Android 7 には SplashScreen の API が無いので、窓の地の絵で出す)。
package io.github.takosasidev.tabspan

import android.os.Build
import android.os.Bundle
import android.view.SurfaceHolder
import android.view.SurfaceView
import android.view.WindowManager
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.slideInVertically
import androidx.compose.animation.slideOutVertically
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.ui.Alignment
import androidx.compose.ui.ExperimentalComposeUiApi
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.input.pointer.pointerInteropFilter
import androidx.compose.ui.layout.layout
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.ui.viewinterop.AndroidView
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import io.github.takosasidev.tabspan.link.PcEntry
import java.text.DateFormat
import java.util.Date

class MainActivity : ComponentActivity() {
    private lateinit var connector: Connector

    override fun onCreate(savedInstanceState: Bundle?) {
        // 起動画面のテーマ(Theme.TabSpan.Launch)から普段のテーマへ。窓の地を無地に戻す
        setTheme(R.style.Theme_TabSpan)
        super.onCreate(savedInstanceState)
        AppLog.init(this)
        AppLog.i("app ${BuildConfig.VERSION_NAME} on ${Build.MODEL} API ${Build.VERSION.SDK_INT}")
        connector = Connector.get(this)
        setContent {
            TabSpanTheme {
                val ui = connector.ui
                SystemBars(ui.screen == Screen.VIDEO)
                // 映像の画面では戻る操作でメニューを出し入れする(ナビゲーションバーは引き出して使う)
                BackHandler(enabled = ui.screen != Screen.HOME) {
                    when (ui.screen) {
                        Screen.VIDEO -> connector.setMenu(!ui.menuOpen)
                        Screen.SETTINGS -> connector.closeSettings()
                        else -> connector.cancel()
                    }
                }
                when (ui.screen) {
                    Screen.HOME -> HomeScreen(ui, connector)
                    Screen.PAIRING -> PairingScreen(ui, connector)
                    Screen.VIDEO -> VideoScreen(ui, connector)
                    Screen.SETTINGS -> SettingsScreen(ui, connector)
                }
            }
        }
    }

    override fun onStart() {
        super.onStart()
        connector.onForeground()
    }

    override fun onStop() {
        super.onStop()
        connector.onBackground()
    }

    @Composable
    private fun SystemBars(video: Boolean) {
        DisposableEffect(video) {
            val controller = WindowCompat.getInsetsController(window, window.decorView)
            if (video) {
                window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
                controller.systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
                controller.hide(WindowInsetsCompat.Type.systemBars())
            } else {
                window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
                controller.show(WindowInsetsCompat.Type.systemBars())
            }
            onDispose { }
        }
    }
}

@Composable
private fun text(t: UiText): String = stringResource(t.id, *t.args)

/** ホームとペアリングの地: 上に見出しの行、その下を中央寄せの幅 640dp の列にする(10 インチの横でも行が長くなりすぎない)。 */
@Composable
private fun Page(header: @Composable () -> Unit, body: @Composable () -> Unit) {
    Column(
        Modifier.fillMaxSize().background(MaterialTheme.colorScheme.background).safeDrawingPadding()
            .padding(horizontal = 32.dp, vertical = 8.dp),
    ) {
        header()
        Column(
            Modifier.fillMaxWidth().weight(1f).verticalScroll(rememberScrollState()),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            Column(
                Modifier.widthIn(max = 640.dp).fillMaxWidth().padding(vertical = 24.dp),
                verticalArrangement = Arrangement.spacedBy(16.dp),
            ) { body() }
        }
    }
}

/** 状態の点と文。[label] は上の行(「待機中 / 接続中 / 問題あり」。無ければ文だけ)。 */
@Composable
private fun StatusPanel(tone: Tone, label: String?, detail: String) {
    Panel {
        Row(Modifier.padding(24.dp), verticalAlignment = Alignment.Top) {
            Box(Modifier.padding(top = 6.dp)) { StateDot(tone) }
            Spacer(Modifier.width(16.dp))
            Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                label?.let { Text(it, style = MaterialTheme.typography.titleMedium, color = toneColor(tone)) }
                Text(
                    detail, style = MaterialTheme.typography.bodyLarge,
                    color = if (label == null && tone == Tone.PROBLEM) Palette.Warning else MaterialTheme.colorScheme.onSurface,
                )
            }
        }
    }
}

/** 主のボタン(塗り)。高さは 56dp 以上。 */
@Composable
fun PrimaryButton(label: String, modifier: Modifier = Modifier, onClick: () -> Unit) {
    Button(onClick = onClick, modifier = modifier.heightIn(min = BUTTON_HEIGHT)) {
        Text(label, style = MaterialTheme.typography.labelLarge)
    }
}

/** 二番目のボタン(枠だけ)。[color] は文字と枠の色(既定は本文の色と、補足の色を薄めた枠。区切り線の色では実機で枠が見えなかった)。 */
@Composable
fun SecondaryButton(label: String, modifier: Modifier = Modifier, color: Color? = null, onClick: () -> Unit) {
    OutlinedButton(
        onClick = onClick,
        modifier = modifier.heightIn(min = BUTTON_HEIGHT),
        border = BorderStroke(1.dp, color ?: Palette.TextMuted.copy(alpha = 0.55f)),
        // 色つき(切断・解除)は地もうっすら塗って目立たせる
        colors = ButtonDefaults.outlinedButtonColors(
            containerColor = color?.copy(alpha = 0.12f) ?: Color.Transparent,
            contentColor = color ?: Palette.Text,
        ),
    ) {
        Text(label, style = MaterialTheme.typography.labelLarge)
    }
}

/** ホームとペアリングのボタンは列の幅いっぱい。 */
private val Wide = Modifier.fillMaxWidth()

@Composable
private fun HomeScreen(ui: UiState, connector: Connector) {
    val tone = toneOf(ui)
    Page(header = {
        ScreenHeader(stringResource(R.string.app_name), R.string.btn_settings, logo = true) { connector.openSettings() }
    }) {
        val label = when (tone) {
            Tone.BUSY -> R.string.state_connecting
            Tone.PROBLEM -> R.string.state_problem
            else -> R.string.state_idle
        }
        val detail = ui.message?.let { text(it) } ?: stringResource(if (ui.pcs.isEmpty()) R.string.home_no_pc else R.string.home_ready)
        StatusPanel(tone, stringResource(label), detail)
        if (ui.pcs.isNotEmpty()) {
            Text(
                stringResource(R.string.settings_pcs), style = MaterialTheme.typography.titleSmall, color = Palette.Accent,
                modifier = Modifier.padding(start = 8.dp, top = 8.dp),
            )
            Panel {
                ui.pcs.forEachIndexed { i, pc ->
                    if (i > 0) HorizontalDivider(color = Palette.Border)
                    PcSummary(pc)
                }
            }
        }
        Spacer(Modifier.height(8.dp))
        if (ui.pcs.isNotEmpty()) {
            when {
                ui.busy -> SecondaryButton(stringResource(R.string.btn_cancel), Wide) { connector.cancel() }
                // 断られた・見つからなかった後は「もう一度」(画面設計書 A1)
                tone == Tone.PROBLEM -> PrimaryButton(stringResource(R.string.btn_retry), Wide) { connector.connect() }
                else -> PrimaryButton(stringResource(R.string.btn_connect), Wide) { connector.connect() }
            }
            SecondaryButton(stringResource(R.string.btn_add_pc), Wide) { connector.startPairing() }
        } else {
            // PC がまだ無いときは「PC を追加」が主の操作
            PrimaryButton(stringResource(R.string.btn_add_pc), Wide) { connector.startPairing() }
        }
    }
}

/** ホームの PC の行(見るだけ。つなぐ先は Connector が順に試す)。 */
@Composable
private fun PcSummary(pc: PcEntry) {
    Column(Modifier.fillMaxWidth().padding(horizontal = 24.dp, vertical = 16.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Text(pc.pcName, style = MaterialTheme.typography.titleLarge, color = MaterialTheme.colorScheme.onSurface)
        val sub = ArrayList<String>()
        if (pc.pairedAt > 0) sub += stringResource(R.string.settings_paired_on, DateFormat.getDateInstance(DateFormat.MEDIUM).format(Date(pc.pairedAt)))
        pc.lastHost?.let { sub += stringResource(R.string.home_last_address, it) }
        if (sub.isNotEmpty()) Text(sub.joinToString("    "), style = MaterialTheme.typography.bodyMedium, color = Palette.TextMuted)
    }
}

@Composable
private fun PairingScreen(ui: UiState, connector: Connector) {
    Page(header = { ScreenHeader(stringResource(R.string.pair_title)) }) {
        ui.pairCode?.let { code ->
            Panel {
                Column(
                    Modifier.fillMaxWidth().padding(32.dp),
                    horizontalAlignment = Alignment.CenterHorizontally,
                    verticalArrangement = Arrangement.spacedBy(24.dp),
                ) {
                    Text(stringResource(R.string.pair_compare), style = MaterialTheme.typography.bodyLarge, color = Palette.Text, textAlign = TextAlign.Center)
                    // 1 桁ずつ升に入れる(PC の画面と見比べやすく)
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        code.forEach { digit ->
                            Box(
                                Modifier.size(width = 64.dp, height = 88.dp)
                                    .background(Palette.SurfaceAlt, MaterialTheme.shapes.medium)
                                    .border(1.dp, Palette.Accent.copy(alpha = 0.5f), MaterialTheme.shapes.medium),
                                contentAlignment = Alignment.Center,
                            ) {
                                Text(digit.toString(), fontSize = 48.sp, fontFamily = FontFamily.Monospace, fontWeight = FontWeight.SemiBold, color = Palette.Accent)
                            }
                        }
                    }
                    Text(stringResource(R.string.pair_hint), style = MaterialTheme.typography.bodyLarge, color = Palette.TextMuted, textAlign = TextAlign.Center)
                }
            }
        }
        ui.message?.let { StatusPanel(toneOf(ui), null, text(it)) }
        Spacer(Modifier.height(8.dp))
        // 待っている間は「やめる」、終わった後は「戻る」(どちらも cancelPairing でホームへ)
        SecondaryButton(stringResource(if (ui.busy) R.string.btn_cancel else R.string.btn_back), Wide) { connector.cancelPairing() }
    }
}

@OptIn(ExperimentalComposeUiApi::class)
@Composable
private fun VideoScreen(ui: UiState, connector: Connector) {
    BoxWithConstraints(Modifier.fillMaxSize().background(Color.Black)) {
        val rect = FitRect.fit(constraints.maxWidth, constraints.maxHeight, ui.videoWidth, ui.videoHeight)
        // SurfaceView そのものを表示の矩形の大きさにする(余白は黒い箱)
        AndroidView(
            factory = { context ->
                SurfaceView(context).apply {
                    holder.addCallback(object : SurfaceHolder.Callback {
                        override fun surfaceCreated(holder: SurfaceHolder) = connector.surfaceChanged(holder.surface)
                        override fun surfaceChanged(holder: SurfaceHolder, format: Int, width: Int, height: Int) = Unit
                        override fun surfaceDestroyed(holder: SurfaceHolder) = connector.surfaceChanged(null)
                    })
                }
            },
            modifier = Modifier
                .offset { IntOffset(rect.x, rect.y) }
                .layout { measurable, _ ->
                    val placeable = measurable.measure(Constraints.fixed(rect.width, rect.height))
                    layout(placeable.width, placeable.height) { placeable.place(0, 0) }
                },
        )
        val waiting = when {
            ui.paused -> R.string.video_paused
            !ui.firstFrame -> R.string.video_waiting
            else -> null
        }
        waiting?.let {
            Text(stringResource(it), color = Color.White, modifier = Modifier.align(Alignment.Center))
        }
        if (ui.showOverlay) {
            Text(
                stringResource(R.string.overlay_format, ui.fps, ui.latencyMs, ui.dropped, ui.videoWidth, ui.videoHeight),
                color = Color.White,
                fontSize = 12.sp,
                fontFamily = FontFamily.Monospace,
                modifier = Modifier.padding(8.dp).background(Color(0x99000000)).padding(horizontal = 6.dp, vertical = 2.dp),
            )
        }
        // タッチは PC へ送る(SurfaceView の上に重ねた透明な面で受ける。座標は FitRect と同じ面)
        val currentRect by rememberUpdatedState(rect)
        if (ui.menuOpen) {
            // シートの外を押したら閉じる(シートが出ている間はタッチを PC に送らない)
            Box(Modifier.fillMaxSize().background(Color(0x66000000)).pointerInput(Unit) { detectTapGestures { connector.setMenu(false) } })
        } else {
            Box(Modifier.fillMaxSize().pointerInteropFilter { connector.onTouch(it, currentRect); true })
            // 上の真ん中の薄いつまみ: 押すとメニューを開く(戻る操作でも開ける)。タッチの面より後に置くので、
            // つまみの上の押しはこちらが受け、PC へは送らない(重なった兄弟では上の物だけが押しを受ける)
            MenuHandle(Modifier.align(Alignment.TopCenter)) { connector.setMenu(true) }
        }
        // 下から出るシート(A4)。別の窓を作らない(映像の間に隠したバーを出さない)
        AnimatedVisibility(
            visible = ui.menuOpen,
            enter = slideInVertically { it },
            exit = slideOutVertically { it },
            modifier = Modifier.align(Alignment.BottomCenter),
        ) {
            VideoMenu(ui, connector)
        }
    }
}

/** 映像の上の端のつまみ。押せる範囲は 96x48dp、見える形は小さく薄い(映像をなるべく隠さない)。 */
@Composable
private fun MenuHandle(modifier: Modifier = Modifier, onOpen: () -> Unit) {
    Box(
        modifier
            .size(width = 96.dp, height = 48.dp)
            .clickable(onClickLabel = stringResource(R.string.video_menu_open), onClick = onOpen),
        contentAlignment = Alignment.TopCenter,
    ) {
        Box(
            Modifier.size(width = 64.dp, height = 20.dp).alpha(0.35f)
                .background(Palette.Surface, RoundedCornerShape(bottomStart = 12.dp, bottomEnd = 12.dp)),
            contentAlignment = Alignment.Center,
        ) {
            Box(Modifier.size(width = 28.dp, height = 4.dp).background(Palette.Text, RoundedCornerShape(2.dp)))
        }
    }
}

@Composable
private fun VideoMenu(ui: UiState, connector: Connector) {
    val shape = RoundedCornerShape(topStart = 24.dp, topEnd = 24.dp)
    Column(
        Modifier
            .widthIn(min = 360.dp, max = 600.dp)
            .background(Palette.Surface, shape)
            .border(1.dp, Palette.Border, shape)
            .pointerInput(Unit) { detectTapGestures { } } // シートの上の押しは下へ通さない
            .padding(top = 12.dp, bottom = 24.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        // つまみの印(下から出たシートだと分かるように)
        Box(Modifier.align(Alignment.CenterHorizontally).size(width = 40.dp, height = 4.dp).background(Palette.Border, RoundedCornerShape(2.dp)))
        SettingSwitch(
            R.string.menu_touch, ui.deviceTouch, enabled = ui.pcTouch,
            supporting = if (ui.pcTouch) null else stringResource(R.string.menu_pc_touch_off),
        ) { connector.setDeviceTouch(it) }
        SettingSwitch(R.string.menu_overlay, ui.showOverlay) { connector.setOverlay(it) }
        Row(Modifier.padding(horizontal = 24.dp).padding(top = 8.dp), horizontalArrangement = Arrangement.spacedBy(16.dp)) {
            SecondaryButton(stringResource(R.string.menu_disconnect), color = Palette.Danger, modifier = Modifier.weight(1f)) { connector.cancel() }
            PrimaryButton(stringResource(R.string.menu_close), modifier = Modifier.weight(1f)) { connector.setMenu(false) }
        }
    }
}
