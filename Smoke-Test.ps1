$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
[Windows.Forms.Application]::EnableVisualStyles()
$build = Join-Path $PSScriptRoot 'RobloxMultiHub.exe'
$assembly = [Reflection.Assembly]::LoadFrom($build)
$store = $assembly.GetType('RobloxMultiHub.Store')
$testDir = [string]([IO.Path]::Combine([IO.Path]::GetTempPath(), ('ValMultiRBX-Smoke-' + [Guid]::NewGuid().ToString('N'))))
$store::Init($testDir)
$accountType = $assembly.GetType('RobloxMultiHub.Account')
$accounts = $store::Accounts
$account = [Activator]::CreateInstance($accountType)
$account.Username = 'SmokeUser'
$account.Group = 'SmokeGroup'
$account.SavedPlaceId = '12345'
$accounts.Add($account)
for ($i=0; $i -lt 499; $i++) {
 $fake=[Activator]::CreateInstance($accountType)
 $fake.Username='Fake' + $i
 $fake.Group='Test'
 $accounts.Add($fake)
}
[GC]::Collect()
$before=[GC]::GetTotalMemory($true)
$timer=[Diagnostics.Stopwatch]::StartNew()
$formType = $assembly.GetType('RobloxMultiHub.MainForm')
$form = [Activator]::CreateInstance($formType,[object[]]@($false))
try {
 $flags = [Reflection.BindingFlags]'Instance, NonPublic'
 if ($form.Text -ne 'ValMultiRBX') { throw 'Branding mismatch' }
 if ($formType.GetField('currentPage',$flags).GetValue($form) -ne 'Sessions') { throw 'Startup page mismatch' }
 $rows = $formType.GetField('sessionRows',$flags).GetValue($form)
 if ($rows.Items.Count -ne 500 -or $rows.Items[0].Text -ne 'SmokeUser') { throw 'Fake account row missing' }
 $timer.Stop()
 $delta=[GC]::GetTotalMemory($true)-$before
 "500-account constructor: $($timer.ElapsedMilliseconds) ms, managed allocation retained: $([math]::Round($delta/1MB,2)) MiB"
 $timer.Restart()
 $method=$formType.GetMethod('RefreshSessions',$flags)
 for ($i=0; $i -lt 10; $i++) { $method.Invoke($form,$null) }
 $timer.Stop()
 "500-account refresh average: $([math]::Round($timer.Elapsed.TotalMilliseconds/10,2)) ms"
 $filter = $formType.GetField('sessionSearch',$flags).GetValue($form)
 $filter.Text = 'does-not-match'
 if ($rows.Items.Count -ne 0) { throw 'Search did not filter account' }
 $filter.Text = 'SmokeUser'
 if ($rows.Items.Count -ne 1) { throw 'Search did not restore matching account' }
 $queue = $formType.GetField('queueStatus',$flags).GetValue($form)
 if ($queue.Text -ne 'Queue idle') { throw 'Queue did not initialize' }
 $showPage = $formType.GetMethod('ShowPage',$flags)
 $workspace = $formType.GetField('workspace',$flags).GetValue($form)
 $accountPageKey = 'Home'
 $sessions = 'Sessions'
 $null = $showPage.Invoke($form,[object[]]@($accountPageKey))
 if ($workspace.ColumnStyles[0].Width -lt 280) { throw 'Accounts panel did not open' }
 $null = $showPage.Invoke($form,[object[]]@($sessions))
 if ($workspace.ColumnStyles[0].Width -ne 0) { throw 'Sessions did not expand' }
 $review = $formType.GetMethod('ReviewIssue',[Reflection.BindingFlags]'Static, NonPublic')
 $target = [Activator]::CreateInstance($assembly.GetType('RobloxMultiHub.LaunchSpec'))
 $target.PlaceId=12345
 if ($review.Invoke($null,[object[]]@($account,$target)) -ne 'Sign in again from Accounts') { throw 'Review accepted missing login' }
 $entryType = $formType.GetNestedType('QueueEntry',[Reflection.BindingFlags]::NonPublic)
 $entries = $formType.GetField('batch',$flags).GetValue($form)
 $entry = [Activator]::CreateInstance($entryType,$true)
 $entryType.GetField('Account').SetValue($entry,$account)
 $entryType.GetField('Destination').SetValue($entry,$target)
 $entries.Add($entry)
 $method = $formType.GetMethod('ProcessLaunchQueue',$flags)
 $task = $method.Invoke($form,[object[]]@(,$entries))
 $null = $task.GetAwaiter().GetResult()
 if ($entryType.GetField('State').GetValue($entry) -ne 'Failed') { throw 'Queue did not record failed launch' }
 $entryType.GetField('State').SetValue($entry,'Queued')
 $profile = [Activator]::CreateInstance($assembly.GetType('RobloxMultiHub.GamePerformanceProfile'))
 $profile.PlaceId=12345
 $profile.AvailableRamMb=[int]::MaxValue
 $store::Settings.GameProfiles.Add($profile)
 $task = $method.Invoke($form,[object[]]@(,$entries))
 $null=$formType.GetMethod('StopLaunch',$flags).Invoke($form,$null)
 $wait=[Diagnostics.Stopwatch]::StartNew()
 while (!$task.IsCompleted -and $wait.ElapsedMilliseconds -lt 3000) {
   [Windows.Forms.Application]::DoEvents()
   Start-Sleep -Milliseconds 20
 }
 if (!$task.IsCompleted) { throw 'Cancellation did not release memory gate' }
 $null = $task.GetAwaiter().GetResult()
 if ($entryType.GetField('State').GetValue($entry) -ne 'Cancelled') { throw 'Queue did not mark pending item cancelled' }
 $entryType.GetField('State').SetValue($entry,'Failed')
 $null=$formType.GetMethod('SaveRecovery',$flags).Invoke($form,$null)
 $store::LoadSettings()
 $formAgain=[Activator]::CreateInstance($formType,[object[]]@($false))
 try {
   $restored=$formType.GetField('batch',$flags).GetValue($formAgain)
   if ($restored.Count -ne 1 -or $restored[0].State -ne 'Recoverable') { throw 'Saved failed launch did not come back for review' }
   if ($restored[0].Destination.PlaceId -ne 12345) { throw 'Saved launch lost its destination' }
 } finally { $formAgain.Dispose() }
 'PASS: a failed launch survives settings reload and requires review'
 $clientActivity = $formType.GetField('clientActivity',$flags).GetValue($form)
 $activityType = $clientActivity.GetType()
 $idleFor = $activityType.GetMethod('IdleFor',$flags)
 $instance = [Activator]::CreateInstance($assembly.GetType('RobloxMultiHub.Instance'))
 $instance.Pid = 12345
 $instance.Started = [DateTime]::Now.AddMinutes(-20)
 $idle = $idleFor.Invoke($clientActivity,[object[]]@($instance))
 if ($idle.TotalMinutes -lt 19) { throw 'The idle timer did not start from client uptime' }
 $manual = $activityType.GetField('manualInput',$flags).GetValue($clientActivity)
 $clock = $activityType.GetField('clock',$flags).GetValue($clientActivity)
 $manual[[int]12345] = $clock.Elapsed
 $idle = $idleFor.Invoke($clientActivity,[object[]]@($instance))
 if ($idle.TotalSeconds -ge 1) { throw 'Recent manual input did not reset the individual timer' }
 $canFocus = $formType.GetMethod('CanTakeFocus',$flags)
 if ($canFocus.Invoke($form,$null)) { throw 'Anti-AFK can take focus by default' }
 $store::Settings.ChatAntiAfk = $true
 if ($canFocus.Invoke($form,$null)) { throw 'Anti-AFK can take focus without active input hooks' }
 $store::Settings.ChatAntiAfk = $false
 'PASS: client idle uses uptime until manual activity and chat Anti-AFK fails closed without input hooks'
 'PASS: startup, filter, navigation, missing login, queue failure, and cancellation during memory pressure'
} finally {
 $form.Dispose()
}

$legacy = Join-Path $testDir 'Legacy'
$imported = Join-Path $testDir 'Imported'
$null = [IO.Directory]::CreateDirectory($legacy)
$fixture = [byte[]]@(80, 1, 2, 3, 4)
[IO.File]::WriteAllBytes((Join-Path $legacy 'accounts.dat'), $fixture)
[IO.File]::WriteAllText((Join-Path $legacy 'settings.json'), '{"Groups":["SmokeGroup"],"StartupPreset":"Do not start","Layout":{"Rows":3}}')
$importType = $assembly.GetType('RobloxMultiHub.LegacyImport')
$copy = $importType.GetMethod('Copy',[Reflection.BindingFlags]'Static, NonPublic')
$null = $copy.Invoke($null,[object[]]@([string]$legacy,[string]$imported))
$settingsCopy = Get-Content -LiteralPath (Join-Path $imported 'settings.json') -Raw | ConvertFrom-Json
if ($settingsCopy.Groups[0] -ne 'SmokeGroup' -or $settingsCopy.Layout.Rows -ne 3 -or $settingsCopy.StartupPreset) {
 throw 'Legacy import did not isolate its settings'
}
$copiedBytes = [IO.File]::ReadAllBytes((Join-Path $imported 'accounts.dat'))
$originalBytes = [IO.File]::ReadAllBytes((Join-Path $legacy 'accounts.dat'))
if (($copiedBytes -join ',') -ne ($fixture -join ',') -or ($originalBytes -join ',') -ne ($fixture -join ',')) {
 throw 'Legacy account data was altered'
}
'PASS: legacy import preserves account bytes and isolates startup settings'

$transitionType = $assembly.GetType('RobloxMultiHub.GamePresenceTransition')
$transition = [Activator]::CreateInstance($transitionType,$true)
$observe = $transitionType.GetMethod('Observe',[Reflection.BindingFlags]'Instance, NonPublic')
if ($observe.Invoke($transition,[object[]]@(1))) { throw 'Departure fired before entering a game' }
$null=$observe.Invoke($transition,[object[]]@(2))
if ($observe.Invoke($transition,[object[]]@(1))) { throw 'One sample confirmed a departure' }
$null=$observe.Invoke($transition,[object[]]@($null))
if ($observe.Invoke($transition,[object[]]@(0))) { throw 'A missing sample failed to clear confirmation' }
if (!$observe.Invoke($transition,[object[]]@(1))) { throw 'Confirmed departure did not alert' }
if ($observe.Invoke($transition,[object[]]@(1))) { throw 'Departure fired a second time' }
$null=$observe.Invoke($transition,[object[]]@(2))
$null=$observe.Invoke($transition,[object[]]@(0))
if (!$observe.Invoke($transition,[object[]]@(0))) { throw 'Rejoining did not rearm departures' }
'PASS: game departure needs prior gameplay and two valid samples, then alerts once until rejoin'

$store::Settings.FirstRunDone = $true
$store::Settings.CheckUpdates = $false
$store::Settings.CheckLoginsAtStartup = $false
$store::Settings.ShowPresence = $false
$store::Settings.GameExitAlerts = $false
$store::Settings.MultiInstance = $false
$store::Settings.SplitW = 9999
$layoutForm = [Activator]::CreateInstance($formType,[object[]]@($false))
try {
 $layoutForm.Show()
 [Windows.Forms.Application]::DoEvents()
 if ($layoutForm.WindowState -ne [Windows.Forms.FormWindowState]::Maximized) { throw 'App did not start maximized' }
 $pages = $formType.GetField('pages',$flags).GetValue($layoutForm)
 $navigate = $formType.GetMethod('ShowPage',$flags)
 foreach ($mode in @('Maximized','Normal')) {
   if ($mode -eq 'Normal') {
     $chrome = $formType.GetField('btnWinMax',$flags).GetValue($layoutForm)
     $chrome.PerformClick()
     if ($layoutForm.WindowState -ne [Windows.Forms.FormWindowState]::Normal) { throw 'Restore button did not restore the window' }
     $layoutForm.Size = [Drawing.Size]::new(1180, 670)
   }
   foreach ($pageKey in @('Servers','Sessions','Layout','Monitor','Launch','Servers','Settings','Presets','Perf','Help')) {
     $null = $navigate.Invoke($layoutForm,[object[]]@($pageKey))
     [Windows.Forms.Application]::DoEvents()
     if (@($pages.Values | Where-Object Visible).Count -ne 1) { throw "Pages overlap at $pageKey" }
     $page = $pages[$pageKey]
     if ($pageKey -eq 'Servers') {
       $gameGrid = $formType.GetField('lvGames',$flags).GetValue($layoutForm)
       if ($page.ClientSize.Width -lt 470 -or $gameGrid.Width -lt 400) {
         throw "Servers opened compressed in $mode"
       }
     }
     $collapsedControls = @($page.Controls | Where-Object { $_.Visible -and $_.Height -lt 12 -and
         ($_ -is [Windows.Forms.Button] -or $_.GetType().Name -eq 'RoundTextBox') })
     if ($collapsedControls.Count) { throw "A form control collapsed vertically in $pageKey while $mode" }
     if ($page.HorizontalScroll.Visible -or @($page.Controls | Where-Object { $_.Visible -and $_.Right -gt $page.ClientSize.Width }).Count) {
       throw "Horizontal overflow in $pageKey while $mode"
     }
   }
 }
 $themeButton = $formType.GetField('btnTheme',$flags).GetValue($layoutForm)
 $originalTheme = $store::Settings.Theme
 $themeButton.PerformClick()
 if ($store::Settings.Theme -eq $originalTheme) { throw 'Portfolio header theme button did not switch the app theme' }
 $themeButton.PerformClick()
 if ($store::Settings.Theme -ne $originalTheme) { throw 'Portfolio header theme button did not restore the theme' }
 $null=$navigate.Invoke($layoutForm,[object[]]@('Sessions'))
 [Windows.Forms.Application]::DoEvents()
 $groups=$formType.GetField('sessionGroups',$flags).GetValue($layoutForm)
 $groups.GetType().GetMethod('OpenChoices',$flags).Invoke($groups,$null)
 $popup=$groups.GetType().GetField('popup',$flags).GetValue($groups)
 if (!$popup.Visible) { throw 'Custom group dropdown did not open' }
 $choices=$popup.Items[0].Control
 $choices.SelectedIndex=1
 $key = [Windows.Forms.KeyEventArgs]::new([Windows.Forms.Keys]::Enter)
 $choices.GetType().GetMethod('OnKeyDown',$flags).Invoke($choices,[object[]]@($key))
 if ($groups.SelectedIndex -ne 1) { throw 'Keyboard selection in the custom dropdown did not work' }

 $null=$navigate.Invoke($layoutForm,[object[]]@('Layout'))
 [Windows.Forms.Application]::DoEvents()
 $number=$formType.GetField('numGap',$flags).GetValue($layoutForm)
 $stepper=$number.GetType().GetField('stepper',$flags).GetValue($number)
 $value=$number.Value
 $click=[Windows.Forms.MouseEventArgs]::new([Windows.Forms.MouseButtons]::Left,1,8,2,0)
 $stepper.GetType().GetMethod('OnMouseDown',$flags).Invoke($stepper,[object[]]@($click))
 if ($number.Value -ne $value+1) { throw 'The custom stepper did not update the value' }

 $promptType=$assembly.GetType('RobloxMultiHub.GlassPrompt')
 $prompt=$promptType.GetMethod('Show',[Reflection.BindingFlags]'Static, NonPublic',$null,
   [type[]]@([Windows.Forms.IWin32Window],[string],[string],[Windows.Forms.MessageBoxButtons],[Windows.Forms.MessageBoxIcon]),$null)
 $timer=[Windows.Forms.Timer]::new()
 try {
  $timer.Interval=50
  $timer.Add_Tick({
    foreach ($open in [Windows.Forms.Application]::OpenForms) {
      if ($open.Text -eq 'Glass prompt smoke test') {
        $open.DialogResult=[Windows.Forms.DialogResult]::Cancel
        break
      }
    }
  })
  $timer.Start()
  $result=$prompt.Invoke($null,[object[]]@($layoutForm,'Test message','Glass prompt smoke test',
    [Windows.Forms.MessageBoxButtons]::OKCancel,[Windows.Forms.MessageBoxIcon]::Question))
  if ($result -ne [Windows.Forms.DialogResult]::Cancel) { throw 'The glass prompt did not return its dialog result' }
 } finally { $timer.Dispose() }
 'PASS: custom dropdown keyboard selection, number stepper, and confirmation dialog'
 'PASS: first Servers visit, visible controls, maximized and restored page width, and theme switching'
} finally { $layoutForm.Dispose() }
