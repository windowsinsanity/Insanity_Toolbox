using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using System.Globalization;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Web.Script.Serialization;
using System.Net.Http;
using System.Windows.Automation;

partial class Toolbox {

 static readonly string[] groupNames="Multimedia & priority|Game Bar, DVR & fullscreen|GPU|Mouse & keyboard|Responsiveness|Visual effects|Background & telemetry|System, disk & power|Network|Timer, MMCSS & memory|Game Bar, fullscreen & DWM|GPU & security|Power & storage|Input & audio|Interface & visuals|Notifications, ads & apps|Telemetry & background|Advanced network|Services & mitigations".Split('|');
 static readonly int[] endOfGroup={7,15,17,24,30,35,43,49,50,61,71,76,85,92,103,124,133,149,155};
 static readonly Rule[] catalog=CreateCatalog();
 static Rule[] CreateCatalog(){return RuleText.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(line=>new Rule(line.Split('|'))).ToArray();}
 class Rule{
  public int id,group;public bool machine;public string code,path,keys,op,risk,title,note;
  public bool native{get{return id==59||id==77||id==82||id==93;}}
  public bool check{get{return op=="?";}}
  public bool adapter{get{return id==50||id==149;}}
  public bool game{get{return id==70;}}
  public bool text{get{return op=="swap"||op=="layer"||op=="prompt"||(op.StartsWith("s")&&op!="service");}}
  public string scope{get{return machine?"This PC":"My account";}}
  public string category{get{return ((char)(65+group))+"  ·  "+groupNames[group];}}
  public string searchText;
  public Rule(string[] p){
   code=p[0];id=int.Parse(code);group=id==73?2:Array.FindIndex(endOfGroup,t=>t>=id);
   machine=p[1]=="M";path=p[2];keys=p[3];op=p[4];risk=p[5];title=p[6];note=p[7];
   searchText=string.Join(" ",code,category,title,keys,risk,note,path);
  }
  public bool Match(string q){
   int i;
   if(int.TryParse(q.TrimStart('#'),out i))return i==id;
   return q.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).All(s=>searchText.IndexOf(s,StringComparison.OrdinalIgnoreCase)>=0);
  }
 }
 // Entries are compiled into the application. Presets can only refer to numbered IDs.
 const string RuleText=@"
001|M|SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile|NetworkThrottlingIndex|4294967295|Advanced|Remove multimedia network throttling|Requests unrestricted multimedia network processing. Higher packet rates can increase CPU load.
002|M|SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile|SystemResponsiveness|0|Legacy|Request zero MMCSS responsiveness|Windows clamps this request to 20. It does not give games every CPU cycle.
003|M|SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games|GPU Priority|8|Legacy|Games task GPU priority of 8|Stores the legacy GPU priority hint. MMCSS does not currently use this field.
004|M|SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games|Priority|6|Advanced|Games task CPU priority of 6|Applies to threads registered with the Games task. Scheduling category affects priority.
005|M|SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games|Scheduling Category|sHigh|Advanced|Use High for the Games task|Other workloads may lose scheduling time when registered game threads are active.
006|M|SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games|SFIO Priority|sHigh|Legacy|High scheduled I/O priority for games|Sets a legacy multimedia field. No improvement in storage speed is implied.
007|M|SYSTEM\CurrentControlSet\Control\PriorityControl|Win32PrioritySeparation|38|Experimental|Foreground scheduling split|Uses the 0x26 foreground scheduling preference. Background tasks may be less responsive.
008|U|System\GameConfigStore|GameDVR_Enabled|0|User|Disable per-user Game DVR|Turns off the account's Game DVR preference. Existing clips stay in place.
009|U|System\GameConfigStore|GameDVR_FSEBehaviorMode|2|Experimental|Fullscreen behavior mode|Requests mode 2. Results depend on the game, graphics API and Windows build.
010|U|System\GameConfigStore|GameDVR_HonorUserFSEBehaviorMode|1|Experimental|Honor the user's fullscreen preference|Requests the per-user fullscreen mode on builds that recognize this flag.
011|U|System\GameConfigStore|GameDVR_DXGIHonorFSEWindowsCompatible|1|Experimental|Use DXGI fullscreen compatibility|Sets a build-dependent GameConfigStore compatibility flag.
012|U|Software\Microsoft\Windows\CurrentVersion\GameDVR|AppCaptureEnabled|0|User|Disable application capture|Turns off the app recording preference for this account.
013|M|SOFTWARE\Policies\Microsoft\Windows\GameDVR|AllowGameDVR|0|Policy|Block Game DVR by policy|Requests that Windows recording and broadcasting be unavailable across accounts.
014|U|Software\Microsoft\GameBar|UseNexusForGameBarEnabled|0|User|Disable the controller Game Bar shortcut|Stops the controller button from opening Game Bar on supported builds.
015|U|Software\Microsoft\GameBar|AutoGameModeEnabled|1|User|Enable automatic Game Mode|Requests Game Mode when Windows recognizes a running game.
016|M|SYSTEM\CurrentControlSet\Control\GraphicsDrivers|HwSchMode|2|Hardware|Request hardware GPU scheduling|Requires GPU and driver support. Confirm the active state in Windows graphics settings after restarting.
017|M|SYSTEM\CurrentControlSet\Control\GraphicsDrivers|TdrDelay|?|Driver test|GPU timeout for Unreal Engine|Reads the GPU scheduler timeout. Driver debugging overrides can leave the display frozen for longer.
018|U|Control Panel\Mouse|MouseSpeed|s0|User|Turn off mouse acceleration|Removes the Windows pointer acceleration mode. A game using raw input may bypass it.
019|U|Control Panel\Mouse|MouseThreshold1|s0|User|Set mouse acceleration threshold 1 to zero|Changes the first acceleration threshold. Its effect depends on mouse speed mode.
020|U|Control Panel\Mouse|MouseThreshold2|s0|User|Set mouse acceleration threshold 2 to zero|Changes the second acceleration threshold independently of sensitivity.
021|U|Control Panel\Mouse|MouseSensitivity|s10|User|Set mouse sensitivity to the midpoint|Uses position 10 on the Windows 1–20 pointer speed scale.
022|U|Control Panel\Accessibility\StickyKeys|Flags|prompt|User|Suppress the Sticky Keys shortcut prompt|Clears the shortcut and confirmation flags while keeping other accessibility settings.
023|U|Control Panel\Accessibility\Keyboard Response|Flags|prompt|User|Suppress the Filter Keys shortcut prompt|Disables shortcut activation and its prompt. Other Filter Keys flags are preserved.
024|U|Control Panel\Accessibility\ToggleKeys|Flags|prompt|User|Suppress the Toggle Keys shortcut prompt|Disables the keyboard shortcut and its prompt without changing other flags.
025|U|Control Panel\Desktop|MenuShowDelay|s0|User|Remove classic menu hover delay|Opens classic submenus immediately. Menus may open while the pointer passes over them.
026|U|Control Panel\Desktop|AutoEndTasks|s1|Data loss|End tasks automatically at sign-out|Unsaved edits can be lost if Windows closes an app before it finishes saving.
027|U|Control Panel\Desktop|HungAppTimeout|s1000|Advanced|Mark an app unresponsive after 1 second|Busy applications may appear unresponsive sooner.
028|U|Control Panel\Desktop|WaitToKillAppTimeout|s2000|Data loss|Limit app shutdown wait to 2 seconds|Shortening the shutdown window can lose unsaved application data.
029|U|Control Panel\Desktop|LowLevelHooksTimeout|s1000|Advanced|Set the input hook timeout to 1 second|Changes the low-level hook timeout preference. Mouse polling speed is separate.
030|M|SYSTEM\CurrentControlSet\Control|WaitToKillServiceTimeout|s2000|Data loss|Limit service shutdown wait to 2 seconds|Services may be interrupted while saving work. This affects every user.
031|U|Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects|VisualFXSetting|2|User|Select the best performance visual preset|Stores the preset choice. Use Performance Options to apply the full set of visual effects.
032|U|Control Panel\Desktop\WindowMetrics|MinAnimate|s0|User|Disable minimize and maximize animations|Reduces motion when opening and minimizing windows.
033|U|Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced|TaskbarAnimations|0|User|Turn off taskbar animations|Disables taskbar button animations where supported by Explorer.
034|U|Software\Microsoft\Windows\CurrentVersion\Themes\Personalize|EnableTransparency|0|User|Turn off transparency effects|Requests opaque Windows surfaces for the current account.
035|U|Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced|ListviewShadow|0|User|Remove desktop icon label shadows|Reduces shadow effects. Text on bright wallpapers can be harder to read.
036|U|Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications|GlobalUserDisabled|1|Legacy|Limit background activity for packaged apps|Applies the older per-user background app preference. Check app-specific settings on Windows 11.
037|M|SOFTWARE\Policies\Microsoft\Windows\AppPrivacy|LetAppsRunInBackground|2|Policy|Deny background activity for packaged apps|May delay notifications and prevent apps from refreshing in the background.
038|M|SOFTWARE\Policies\Microsoft\Windows\DataCollection|AllowTelemetry|1|Policy|Request required diagnostic data only|Uses the required data tier for Windows Pro. Organization policy and edition determine the effective setting.
039|M|SOFTWARE\Policies\Microsoft\Windows\System|EnableActivityFeed|0|Policy|Disable the activity feed|Requests that Windows stop exposing the cross-device activity feed.
040|M|SOFTWARE\Policies\Microsoft\Windows\CloudContent|DisableWindowsConsumerFeatures|1|Policy|Turn off Microsoft consumer experiences|Limits suggested consumer content on eligible editions. Windows Pro may ignore this policy.
041|U|Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager|SilentInstalledAppsEnabled|0|User|Block silent installation of promoted apps|Limits future app offers and leaves current installations alone.
042|M|SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU|NoAutoRebootWithLoggedOnUsers|1|Policy|Avoid a scheduled reboot while signed in|Applies to scheduled automatic update installs. Deadlines and restart policies can take priority.
043|M|SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting|Disabled|1|Policy|Turn off Windows Error Reporting by policy|Stops automated problem reports on supported configurations. Troubleshooting information may be reduced.
044|M|SYSTEM\CurrentControlSet\Control\Session Manager\Power|HiberbootEnabled|0|System|Disable Fast Startup|Requests a full boot after shutdown. Restart behavior and hibernation availability are separate.
045|M|SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management|DisablePagingExecutive|1|Advanced|Keep pageable system code resident|Can increase memory pressure. Avoid on devices with limited RAM.
046|M|SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters|EnablePrefetcher|0|Legacy|Disable the legacy prefetch preference|May slow application startup. Modern storage management can ignore this flag.
047|M|SYSTEM\CurrentControlSet\Control\FileSystem|NtfsDisableLastAccessUpdate|1|Advanced|Disable NTFS last-access updates|Requests user-managed mode with access updates off. Backup or archiving tools may rely on this timestamp.
048|M|SYSTEM\CurrentControlSet\Control\FileSystem|NtfsDisable8dot3NameCreation|1|Advanced|Disable creation of new NTFS short names|Old installers may need 8.3 names. Existing short names are retained.
049|M|SYSTEM\CurrentControlSet\Control\Power\PowerThrottling|PowerThrottlingOff|1|Policy|Turn off power throttling|Background tasks may consume more power and generate more heat.
050|M|SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces|TcpAckFrequency,TCPNoDelay|pair|Experimental|Adjust ACK frequency and Nagle behavior|Requests both TCP flags on the selected adapter only. This can increase packet overhead and does not change UDP.
051|M|SYSTEM\CurrentControlSet\Services\MMCSS|NoLazyMode|1|Experimental|Request MMCSS NoLazyMode|Undocumented scheduler request. Current systems may ignore it.
052|M|SYSTEM\CurrentControlSet\Services\MMCSS|AlwaysOn|1|Experimental|Request MMCSS AlwaysOn|Undocumented multimedia scheduler flag. Active clocks are controlled separately.
053|M|SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games|Affinity|0|Advanced|Remove the Games task CPU affinity mask|Lets the scheduler choose processors for the multimedia task.
054|M|SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games|Clock Rate|10000|Legacy|Set the game task clock-rate hint|Stores a 10000-unit hint. This legacy field does not change the hardware clock.
055|M|SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games|Background Only|sFalse|Advanced|Make the Games task foreground-aware|Allows MMCSS to take foreground status into account.
056|M|SYSTEM\CurrentControlSet\Control\Session Manager\kernel|GlobalTimerResolutionRequests|1|Experimental|Request global timer resolution behavior|Changes how supported builds handle requests. Applications still have to request a resolution.
057|M|SYSTEM\CurrentControlSet\Control\Session Manager\kernel|DistributeTimers|1|Experimental|Request distribution of timers|Applies a kernel scheduling hint whose behavior varies by build.
058|M|SYSTEM\CurrentControlSet\Control\Session Manager\kernel|SerializeTimerExpiration|0|Experimental|Turn off timer expiration serialization|This undocumented kernel hint can be ignored. Check stability after a restart.
059|M|SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management|DisablePageCombining|?|Windows|Memory page combining|Combine identical memory pages to save RAM. Off can increase memory use. A restart may be required.
060|M|SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management|LargeSystemCache|0|Advanced|Use the workstation system cache preference|Favors typical desktop applications over a large file-server cache.
061|M|SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management|ClearPageFileAtShutdown|?|Security|Pagefile clearing at shutdown|Shows whether the pagefile clearing policy is configured. The toolbox leaves this protection alone.
062|U|System\GameConfigStore|GameDVR_FSEBehavior|2|Experimental|Game DVR fullscreen behavior|Sets the older fullscreen behavior field to 2. Game-specific compatibility can take priority.
063|U|System\GameConfigStore|GameDVR_DSEBehavior|2|Experimental|Game DVR desktop behavior|Requests the desktop presentation compatibility value 2 on supported builds.
064|U|Software\Microsoft\Windows\CurrentVersion\GameDVR|HistoricalCaptureEnabled|0|User|Disable capture history|Stops the background recording preference. Existing recordings stay in place.
065|U|Software\Microsoft\Windows\CurrentVersion\GameDVR|AudioCaptureEnabled|0|User|Turn off audio in game captures|Stops Windows game capture from recording audio. Playback is unchanged.
066|U|Software\Microsoft\Windows\CurrentVersion\GameDVR|CursorCaptureEnabled|0|User|Exclude the cursor from game recordings|Hides the mouse pointer in supported Windows game captures.
067|U|Software\Microsoft\GameBar|ShowStartupPanel|0|Legacy|Hide the Game Bar opening panel|Turns off the older startup panel on Game Bar versions that honor this flag.
068|M|SOFTWARE\Microsoft\PolicyManager\default\ApplicationManagement\AllowGameDVR|value|?|Windows|Game DVR policy template|Reads the default policy template. Use 013 to set the actual machine policy.
069|U|Software\Microsoft\DirectX\UserGpuPreferences|DirectXUserGlobalSettings|swap|Hardware|Enable swap effect upgrade|Updates only the SwapEffectUpgradeEnable token. Other DirectX options are preserved.
070|U|Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers|@game|layer|Hardware|Disable fullscreen optimizations for a game|Adds one compatibility flag to the selected local EXE. Its other compatibility options are preserved.
071|M|SOFTWARE\Microsoft\Windows\Dwm|OverlayTestMode|5|Experimental|Disable multiplane overlay|An optional display troubleshooting override. It can change composition and power use.
072|M|SYSTEM\CurrentControlSet\Control\GraphicsDrivers\Scheduler|VsyncIdleTimeout|?|Driver test|Vsync idle timeout|Shows the graphics scheduler override. Its units and driver support are undocumented.
073|M|SYSTEM\CurrentControlSet\Control\GraphicsDrivers|TdrDdiDelay|?|Driver test|Unreal Engine driver exit timeout|Shows the timeout for threads exiting the driver. This is a driver testing setting.
074|M|SYSTEM\CurrentControlSet\Control\GraphicsDrivers|EnablePreemption|?|Driver test|GPU preemption|Driver support varies. Forcing a scheduler override can affect display responsiveness.
075|M|SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity|Enabled|?|Security|Memory Integrity|Check the configured preference and the running Windows virtualization services.
076|M|SYSTEM\CurrentControlSet\Control\DeviceGuard|EnableVirtualizationBasedSecurity|?|Security|Virtualization-based security|Inspect the VBS configuration and runtime status. Boot policies can take precedence.
077|M|SYSTEM\CurrentControlSet\Control\Power|HibernateEnabled|?|Windows|Hibernation file|Use Windows power controls. Turning this off also disables Fast Startup. Choose Full or Reduced in Power & Sleep.
078|M|SYSTEM\CurrentControlSet\Control\Power|CsEnabled|?|Legacy|Classic Connected Standby flag|Check the old flag and view the sleep models that Windows actually supports.
079|M|SYSTEM\CurrentControlSet\Control\Power\PowerSettings\54533251-82be-4824-96c1-47b60b740d00\0cc5b647-c1df-4637-891a-dec35c318583|Attributes|unhide|Hardware|Expose minimum processor core parking|Makes the core-parking control visible where supported. No power plan is selected or edited.
080|M|SYSTEM\CurrentControlSet\Services\USB|DisableSelectiveSuspend|1|Legacy|Disable legacy USB selective suspend|May increase battery use. Individual device power policies can still apply.
081|M|SYSTEM\CurrentControlSet\Control\Power|EnergyEstimationDisabled|1|Experimental|Disable energy estimation|Requests a legacy energy-estimation override. Battery estimates may change.
082|M|SYSTEM\CurrentControlSet\Services\stornvme\Parameters\Device|IdlePowerMode|?|Hardware|Longer NVMe idle timeout|Set the primary idle timeout to 60 seconds on AC power. Off restores the saved timeout for the current plan. May increase power use.
083|M|SYSTEM\CurrentControlSet\Control\FileSystem|NtfsMemoryUsage|2|Advanced|Increase NTFS memory usage|Allows a larger NTFS cache allocation. This can increase memory pressure.
084|M|SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer|NoDriveTypeAutoRun|255|Policy|Turn off AutoRun for all drive types|Requests that Windows skip AutoRun actions for all drives.
085|M|SYSTEM\CurrentControlSet\Services\Ndu|Start|?|Driver|Network Data Usage driver startup|This kernel driver tracks network use. Disabling it can break metering. Review current totals in Data Usage.
086|U|Control Panel\Keyboard|KeyboardDelay|s0|User|Shortest keyboard repeat delay|Starts repeating a held key after the shortest Windows delay.
087|U|Control Panel\Keyboard|KeyboardSpeed|s31|User|Fastest keyboard repeat rate|Sets the Windows keyboard repeat rate to 31. Hardware scan rates are unaffected.
088|U|Control Panel\Desktop|ForegroundLockTimeout|0|Advanced|Remove the focus lock timeout|Background apps may take focus while you are typing.
089|U|Control Panel\Mouse|SnapToDefaultButton|s0|User|Stop snapping the pointer to dialog buttons|Leaves the pointer in place when a default dialog button appears.
090|M|SYSTEM\CurrentControlSet\Services\mouclass\Parameters|MouseDataQueueSize|16|Experimental|Use a 16-packet mouse queue|A short driver queue can drop input during bursts. Have a recovery method available.
091|M|SYSTEM\CurrentControlSet\Services\kbdclass\Parameters|KeyboardDataQueueSize|16|Experimental|Use a 16-packet keyboard queue|A short driver queue may drop keystrokes under load. Restart required.
092|U|Software\Microsoft\Multimedia\Audio|UserDuckingPreference|3|User|Stop audio reduction during calls|Keeps the volume of other apps unchanged during Windows communications sessions.
093|U|Control Panel\Desktop|UserPreferencesMask|?|Windows|Windows interface effects|Toggle the Windows UI effects flag for this account. Open Performance Options in Details for individual effects.
094|U|Control Panel\Desktop|DragFullWindows|s0|User|Show a window outline while dragging|Requests an outline instead of redrawing window contents during a drag.
095|U|Software\Microsoft\Windows\DWM|EnableAeroPeek|0|User|Turn off Aero Peek|Disables the window-preview preference where the desktop compositor supports it.
096|U|Software\Microsoft\Windows\DWM|AlwaysHibernateThumbnails|1|Legacy|Keep window thumbnail snapshots|Requests the older DWM thumbnail hibernation behavior. Builds may ignore it.
097|U|Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced|DisablePreviewDesktop|1|User|Turn off desktop Peek preview|Limits Explorer's desktop preview on compatible taskbars.
098|U|Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced|TaskbarDa|0|User|Hide Widgets from the taskbar|Hides the Widgets button while retaining its installed components.
099|U|Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced|TaskbarMn|0|Legacy|Hide the classic taskbar Chat icon|For the original Windows 11 Chat integration. Newer Teams versions use separate controls.
100|U|Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced|ShowTaskViewButton|0|User|Hide Task View on the taskbar|Removes the button. Win + Tab remains available.
101|U|Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize|StartupDelayInMSec|0|Legacy|Remove the Explorer startup app delay|Requests an immediate start for sign-in apps. They can compete for resources.
102|M|SOFTWARE\Microsoft\Windows\CurrentVersion\Authentication\LogonUI\BootAnimation|DisableStartupSound|1|System|Turn off the Windows startup sound|Changes the welcome sound preference for this PC.
103|U|Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced|Start_TrackProgs|0|User|Turn off Start app usage tracking|Stops the Start menu preference for frequently used programs.
104|U|Software\Microsoft\Windows\CurrentVersion\PushNotifications|ToastEnabled|0|User|Turn off toast notifications|Notification banners may no longer appear. Review app-specific alerts first.
105|U|Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo|Enabled|0|User|Disable the advertising ID|Limits app access to this account's Windows advertising identifier.
106|U|Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager|SubscribedContent-338388Enabled|0|User|Turn off suggested content 338388|Controls one Windows suggestion channel. Installed applications stay in place.
107|U|Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager|SubscribedContent-338389Enabled|0|User|Turn off suggested content 338389|Limits a Windows tips channel where Content Delivery Manager supports it.
108|U|Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager|SubscribedContent-353694Enabled|0|User|Turn off suggested content 353694|Requests fewer suggested items from this Settings content channel.
109|U|Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager|SubscribedContent-353696Enabled|0|User|Turn off suggested content 353696|Changes this content subscription without changing other channels.
110|U|Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager|SystemPaneSuggestionsEnabled|0|User|Hide system pane suggestions|Requests that Explorer stop showing suggested items in supported panes.
111|U|Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager|SubscribedContent-310093Enabled|0|User|Skip Windows welcome suggestions|Reduces Windows welcome recommendations after updates and sign-in.
112|U|Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager|RotatingLockScreenEnabled|0|User|Turn off rotating lock screen images|Stops the Windows Spotlight rotation preference for this user.
113|U|Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager|OemPreInstalledAppsEnabled|0|User|Block OEM app promotions|Limits future suggested manufacturer applications on supported builds.
114|U|Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager|PreInstalledAppsEnabled|0|User|Block promoted preinstalled apps|Changes the app promotion preference. Existing programs are retained.
115|U|Software\Microsoft\Windows\CurrentVersion\Search|BingSearchEnabled|0|Legacy|Turn off the classic Bing search preference|New Windows Search implementations may ignore this older flag.
116|M|SOFTWARE\Policies\Microsoft\Windows\Windows Search|AllowCortana|0|Legacy|Disable Cortana by policy|Only affects builds with the earlier Cortana integration.
117|M|SOFTWARE\Policies\Microsoft\Windows\Windows Search|DisableWebSearch|1|Policy|Turn off web results in Windows Search|Requests local search on supported editions. This does not change your browser.
118|M|SOFTWARE\Policies\Microsoft\Dsh|AllowNewsAndInterests|0|Policy|Disable Windows Widgets by policy|Sets the PC-wide Widgets policy. Use 098 to hide only your taskbar button.
119|M|SOFTWARE\Policies\Microsoft\Windows\Windows Feeds|EnableFeeds|?|Legacy|Windows 10 News and Interests|Checks for the old Windows 10 policy. Windows 11 uses the separate Widgets policy in 118.
120|M|SOFTWARE\Policies\Microsoft\Windows\Windows Chat|ChatIcon|2|Legacy|Hide Chat by policy|Sets the original Windows 11 Chat policy to Hide where available.
121|M|SOFTWARE\Policies\Microsoft\Edge|StartupBoostEnabled|0|Policy|Turn off Edge startup boost|Requests that Edge avoid preloading during sign-in. Restart the browser.
122|M|SOFTWARE\Policies\Microsoft\Edge|BackgroundModeEnabled|0|Policy|Turn off Edge background mode|Stops Edge background apps from continuing after the last browser window closes, where supported.
123|M|SOFTWARE\Policies\Google\Chrome|BackgroundModeEnabled|0|Policy|Turn off Chrome background mode|Requests that background Chrome applications close with the browser.
124|M|SOFTWARE\Policies\Microsoft\Windows\DataCollection|DoNotShowFeedbackNotifications|1|Policy|Suppress Windows feedback prompts|Limits prompts asking you to rate Windows.
125|M|SOFTWARE\Policies\Microsoft\SQMClient\Windows|CEIPEnable|0|Legacy|Opt out of the legacy improvement program|Only applies to the older Customer Experience Improvement Program.
126|M|SOFTWARE\Policies\Microsoft\Windows\AppCompat|AITEnable|0|Policy|Turn off application impact telemetry|Sets the application compatibility impact reporting preference where supported.
127|M|SOFTWARE\Policies\Microsoft\Windows\AppCompat|DisableInventory|1|Policy|Turn off application inventory|Requests that Windows compatibility inventory be disabled. Upgrade assessments may be less complete.
128|M|SOFTWARE\Policies\Microsoft\Windows\System|PublishUserActivities|0|Policy|Stop publishing user activities|Changes activity history publishing on Windows versions with this feature.
129|M|SOFTWARE\Policies\Microsoft\Windows\System|UploadUserActivities|0|Policy|Stop uploading user activities|Requests that activity history stay local where supported.
130|M|SOFTWARE\Policies\Microsoft\Windows\OneDrive|DisableFileSyncNGSC|1|Policy|Prevent OneDrive file sync|Sync and access to cloud-only files can stop. Make sure required files are available offline first.
131|M|SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization|DODownloadMode|0|Policy|Use HTTP only for Delivery Optimization|Requests downloads from HTTP sources without peer sharing.
132|M|SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU|AUOptions|2|Policy|Notify before Windows Update downloads|Requires an available automatic update service. A disabled-update policy takes precedence.
133|M|SOFTWARE\Policies\Microsoft\MRT|DontReportInfectionInformation|?|Security|Malicious Software Removal Tool reporting|Inspect the reporting policy. The toolbox does not modify malware reporting or scanning.
134|M|SOFTWARE\Policies\Microsoft\Windows\Psched|NonBestEffortLimit|0|Policy|Set the reservable bandwidth limit to zero|Restricts application bandwidth reservations. This does not add bandwidth to the connection.
135|M|SOFTWARE\Microsoft\MSMQ\Parameters|TCPNoDelay|1|Hardware|Request TCPNoDelay for Message Queuing|Only relevant to the installed Microsoft Message Queuing service.
136|M|SYSTEM\CurrentControlSet\Services\Tcpip\Parameters|DefaultTTL|64|Advanced|Set the default IPv4 TTL to 64|Sets the hop limit for outgoing IPv4 packets. This is separate from ping time.
137|M|SYSTEM\CurrentControlSet\Services\Tcpip\Parameters|Tcp1323Opts|1|Legacy|Request legacy TCP window scaling|Uses the scale-only RFC 1323 preference. Modern TCP auto-tuning may take precedence.
138|M|SYSTEM\CurrentControlSet\Services\Tcpip\Parameters|MaxUserPort|65534|Legacy|Set the legacy maximum user port to 65534|Stores the older TCP port ceiling. Modern dynamic port ranges are managed separately.
139|M|SYSTEM\CurrentControlSet\Services\Tcpip\Parameters|TcpTimedWaitDelay|30|Advanced|Request a 30-second TCP TIME_WAIT|May affect port reuse and connection reliability. Modern Windows can override this setting.
140|M|SYSTEM\CurrentControlSet\Services\Tcpip\Parameters|EnableICMPRedirect|0|Advanced|Ignore ICMP redirects|Requests that IPv4 redirect messages be ignored. Avoid changes on managed networks.
141|M|SYSTEM\CurrentControlSet\Services\Tcpip\Parameters|SackOpts|1|Legacy|Request TCP selective acknowledgments|Stores the older SACK preference. Support is negotiated by the TCP stack.
142|M|SYSTEM\CurrentControlSet\Services\Tcpip\Parameters|EnablePMTUDiscovery|1|Advanced|Enable IPv4 path MTU discovery|Requests automatic discovery of the usable packet size on a route.
143|M|SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider|LocalPriority|4|Legacy|Local resolver priority of 4|Legacy ordering hint for local names. Check other resolver priorities before changing this.
144|M|SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider|HostsPriority|5|Legacy|Hosts resolver priority of 5|Legacy lookup order for the hosts file. File contents stay unchanged.
145|M|SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider|DnsPriority|6|Legacy|DNS resolver priority of 6|Sets a legacy provider priority. No DNS server address is changed.
146|M|SYSTEM\CurrentControlSet\Services\Tcpip\ServiceProvider|NetbtPriority|7|Legacy|NetBT resolver priority of 7|Legacy NetBIOS provider order on networks that still use it.
147|M|SYSTEM\CurrentControlSet\Services\Dnscache\Parameters|MaxCacheTtl|86400|Advanced|Limit positive DNS caching to one day|Sets an upper bound of 86400 seconds. DNS records can expire sooner.
148|M|SYSTEM\CurrentControlSet\Services\Dnscache\Parameters|MaxNegativeCacheTtl|0|Advanced|Request no negative DNS caching|Failed lookups can generate more network requests. Application caches may still apply.
149|M|SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces|TcpDelAckTicks|0|Experimental|Set delayed TCP ACK ticks to zero|Requests a legacy delayed-ACK override for the selected adapter. Does not affect UDP.
150|M|SYSTEM\CurrentControlSet\Services\SysMain|Start|service|Service|Disable SysMain startup|Prevents future automatic starts. File and app launch behavior can change.
151|M|SYSTEM\CurrentControlSet\Services\DiagTrack|Start|service|Service|Disable diagnostic tracking startup|Affects Connected User Experiences and Telemetry. Diagnostic information may be limited.
152|M|SYSTEM\CurrentControlSet\Services\dmwappushservice|Start|service|Service|Disable WAP push routing startup|Can affect device management and message delivery. Avoid on managed devices.
153|M|SYSTEM\CurrentControlSet\Services\WerSvc|Start|service|Service|Disable error reporting service startup|May reduce crash troubleshooting and support information.
154|M|SYSTEM\CurrentControlSet\Services\MapsBroker|Start|service|Service|Disable Downloaded Maps startup|Offline maps and their updates may become unavailable.
155|M|SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management|FeatureSettingsOverride,FeatureSettingsOverrideMask|?|Security|CPU speculative-execution mitigations|Checks whether overrides exist. CPU, firmware and OS state determine protection. No mitigation changes are offered.";

}
