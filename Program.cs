using SpotifyAdBlocker;
using System.Diagnostics;
using System.Drawing;
using System.Media;
using System.Windows.Forms;

namespace SpotifyAdBlocker;

static class Program
{
    [STAThread]
    static void Main()
    {
        // ... (Exception handling)

        // Initialize Windows Forms configuration
        ApplicationConfiguration.Initialize();

        var cts = new CancellationTokenSource();
        NotifyIcon? trayIcon = null;
        Config? config = null;

        try
        {
            // 1. Setup Logic Services
            // Load config BEFORE setting SyncContext to avoid deadlocks
            config = Config.LoadOrCreateAsync().GetAwaiter().GetResult();

            // Capture UI Context AFTER config load
            // Manually install context for the main thread so we can marshal back to it later.
            if (SynchronizationContext.Current == null)
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            var uiContext = SynchronizationContext.Current;

            var service = new AdBlockerService(config);
            Logger.Log("Program started.", Logger.LogLevel.Info);
            using var hotkeyManager = new HotkeyManager();

            // 2. Setup Context Menu (Right Click)
            var contextMenu = new ContextMenuStrip();
            
            // Item 1: Current Song Label (Updated dynamically)
            var itemTitle = new ToolStripMenuItem("Aktualnie: ...") { Enabled = false };
            contextMenu.Items.Add(itemTitle);

            // Item 1.5: Last Blocked Info (Dynamic)
            var itemLastBlock = new ToolStripMenuItem("Ostatnia blokada: Brak") { Enabled = false, Visible = false };
            contextMenu.Items.Add(itemLastBlock);
            
            // Item 1.6: Undo Action (Dynamic Shortcut)
            var itemUndo = new ToolStripMenuItem("↩️ Cofnij blokadę", null, (_, _) => service.UndoLastBlock()) { Visible = false };
            contextMenu.Items.Add(itemUndo);

            contextMenu.Items.Add(new ToolStripSeparator());

            // Item 2: Whitelist Submenu (Placeholder - filled dynamically)
            var menuWhitelist = new ToolStripMenuItem("Whitelist (Wyjątki)");
            contextMenu.Items.Add(menuWhitelist);

            // Item 3: Blacklist Submenu (Placeholder - filled dynamically)
            var menuBlacklist = new ToolStripMenuItem("Blacklist (Reklamy)");
            contextMenu.Items.Add(menuBlacklist);

            // Item 3.5: History Submenu
            var menuHistory = new ToolStripMenuItem("Ostatnio zablokowane");
            contextMenu.Items.Add(menuHistory);

            contextMenu.Items.Add(new ToolStripSeparator());

            // Item 4: Config Submenu
            var menuConfig = new ToolStripMenuItem("Konfiguracja");
            menuConfig.DropDownItems.Add("📝 Edytuj plik (Notatnik)", null, (_, _) => 
            {
                try { System.Diagnostics.Process.Start("notepad.exe", Path.Combine(AppContext.BaseDirectory, "config.json")); } catch { }
            });
            menuConfig.DropDownItems.Add("🔄 Przeładuj ustawienia", null, async (_, _) => 
            {
                await service.ReloadConfigAsync();
                trayIcon?.ShowBalloonTip(2000, "Spotify Ad Blocker", "Konfiguracja przeładowana", ToolTipIcon.Info);
            });
            contextMenu.Items.Add(menuConfig);

            contextMenu.Items.Add(new ToolStripSeparator());
            
            // Item 5: Exit
            contextMenu.Items.Add("Zakończ", null, (_, _) => 
            {
                cts.Cancel();
                Application.Exit();
            });

            // Dynamic Content Generation
            contextMenu.Opening += (s, e) =>
            {
                var current = service.GetCurrentTitle();
                itemTitle.Text = string.IsNullOrWhiteSpace(current) ? "Aktualnie: (Brak / Pauza)" : $"Aktualnie: {current}";

                // 1. Rebuild Whitelist Submenu
                foreach (ToolStripItem item in menuWhitelist.DropDownItems.Cast<ToolStripItem>().ToList()) item.Dispose();
                menuWhitelist.DropDownItems.Clear();
                menuWhitelist.DropDownItems.Add("➕ Dodaj obecny", null, (_, _) => service.ExplicitAddToWhitelist());
                menuWhitelist.DropDownItems.Add(new ToolStripSeparator());
                
                var whitelist = service.GetWhitelist();
                if (whitelist.Count == 0)
                {
                    menuWhitelist.DropDownItems.Add(new ToolStripMenuItem("(Lista pusta)") { Enabled = false });
                }
                else
                {
                    // Show last 15 items
                    foreach (var item in whitelist.AsEnumerable().Reverse().Take(15))
                    {
                        var toolItem = new ToolStripMenuItem($"➖ Usuń: {item}");
                        toolItem.Click += (_, _) => service.RemoveSpecificFromWhitelist(item);
                        menuWhitelist.DropDownItems.Add(toolItem);
                    }
                    if (whitelist.Count > 15) menuWhitelist.DropDownItems.Add(new ToolStripMenuItem("... edytuj plik aby zobaczyć więcej") { Enabled = false });
                    
                    menuWhitelist.DropDownItems.Add(new ToolStripSeparator());
                    menuWhitelist.DropDownItems.Add("🗑️ Wyczyść listę", null, (_, _) => 
                    {
                        if (MessageBox.Show("Czy na pewno wyczyścić Whitelist?", "Potwierdzenie", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                        {
                            service.ClearWhitelist();
                        }
                    });
                }

                // 2. Rebuild Blacklist Submenu
                foreach (ToolStripItem item in menuBlacklist.DropDownItems.Cast<ToolStripItem>().ToList()) item.Dispose();
                menuBlacklist.DropDownItems.Clear();
                menuBlacklist.DropDownItems.Add("➕ Dodaj obecny", null, (_, _) => service.ExplicitAddToBlacklist());
                menuBlacklist.DropDownItems.Add(new ToolStripSeparator());

                var blacklist = service.GetBlacklist();
                if (blacklist.Count == 0)
                {
                    menuBlacklist.DropDownItems.Add(new ToolStripMenuItem("(Lista pusta)") { Enabled = false });
                }
                else
                {
                    // Show last 15 items
                    foreach (var item in blacklist.AsEnumerable().Reverse().Take(15))
                    {
                        var toolItem = new ToolStripMenuItem($"➖ Usuń: {item}");
                        toolItem.Click += (_, _) => service.RemoveSpecificFromBlacklist(item);
                        menuBlacklist.DropDownItems.Add(toolItem);
                    }
                    if (blacklist.Count > 15) menuBlacklist.DropDownItems.Add(new ToolStripMenuItem("... edytuj plik aby zobaczyć więcej") { Enabled = false });

                    menuBlacklist.DropDownItems.Add(new ToolStripSeparator());
                    menuBlacklist.DropDownItems.Add("🗑️ Wyczyść listę", null, (_, _) => 
                    {
                        if (MessageBox.Show("Czy na pewno wyczyścić Blacklist?", "Potwierdzenie", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                        {
                            service.ClearBlacklist();
                        }
                    });
                }

                // 3. Rebuild History Submenu
                foreach (ToolStripItem item in menuHistory.DropDownItems.Cast<ToolStripItem>().ToList()) item.Dispose();
                menuHistory.DropDownItems.Clear();
                var history = service.GetBlockHistory();
                if (history.Count == 0)
                {
                    menuHistory.DropDownItems.Add(new ToolStripMenuItem("(Brak historii)") { Enabled = false });
                }
                else
                {
                    foreach (var item in history)
                    {
                        // History restore: We don't know the exact reason anymore, but we can try to guess or just add to whitelist
                        var toolItem = new ToolStripMenuItem($"↩️ Przywróć: {item}");
                        toolItem.Click += (_, _) => service.WhitelistSpecific(item);
                        menuHistory.DropDownItems.Add(toolItem);
                    }
                }
            };

            // 3. Setup Tray Icon
            trayIcon = new NotifyIcon
            {
                Text = "Spotify Ad Blocker",
                ContextMenuStrip = contextMenu,
                Visible = true
            };

            // Load icon from Embedded Resource (Single File compatible, High Quality)
            try 
            {
                var assembly = System.Reflection.Assembly.GetExecutingAssembly();
                // Resource name is usually Namespace.Filename
                using var stream = assembly.GetManifestResourceStream("SpotifyAdBlocker.icon.ico");
                
                if (stream != null)
                {
                    trayIcon.Icon = new Icon(stream);
                }
                else
                {
                    // Fallback should rarely happen if built correctly
                    Logger.Log("Embedded icon resource not found.", Logger.LogLevel.Warning);
                    trayIcon.Icon = SystemIcons.Application;
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"Icon loading failed: {ex.Message}", Logger.LogLevel.Error);
                trayIcon.Icon = SystemIcons.Application;
            }

            // Notification: App Started (v7.0)
            _ = service.PerformNotificationAsync("Spotify Ad Blocker", "Aplikacja uruchomiona i czuwa", ToolTipIcon.Info, AdBlockerService.NotificationCategory.AppEvents);

            // 4. Register Hotkeys (Now safe to show notification if failed)
            if (!hotkeyManager.RegisterHotkeys(config))
            {
                _ = service.PerformNotificationAsync("Błąd skrótów klawiszowych", "Nie udało się zarejestrować skrótów (są używane przez inny program). Zmień je w config.json.", ToolTipIcon.Warning, AdBlockerService.NotificationCategory.Errors);
            }

            // Important: Add message filter to catch hotkeys on the UI thread
            Application.AddMessageFilter(hotkeyManager);

            // 5. Wire up Events (Safe UI Threading)
            CancellationTokenSource? notificationCts = null;
            service.OnNotification += (title, text, icon) =>
            {
                uiContext?.Post(async _ => 
                {
                    // Cancel previous notification task
                    notificationCts?.Cancel();
                    notificationCts?.Dispose();
                    notificationCts = new CancellationTokenSource();
                    var token = notificationCts.Token;

                    try
                    {
                        if (trayIcon == null) return;
                        
                        // 1. Force remove icon to clear notification queue
                        // If multiple notifications come rapidly, the icon stays hidden
                        // until the last one finishes the delay.
                        trayIcon.Visible = false;
                        
                        // 2. Wait for Windows to process the removal
                        await Task.Delay(250, token);
                        
                        // 3. Restore icon and show new notification
                        trayIcon.Visible = true;
                        trayIcon.ShowBalloonTip(3000, title, text, icon); // Use standard time, we kill it manually

                        // 4. Force kill notification after 1 second (custom timeout)
                        await Task.Delay(1000, token);
                        trayIcon.Visible = false;
                        
                        // Give Windows time to realize the icon is gone and kill the toast
                        await Task.Delay(100, token); 
                        
                        trayIcon.Visible = true;
                    }
                    catch (OperationCanceledException)
                    {
                        // A newer notification arrived, abort this one.
                        // Icon remains invisible, letting the newer task handle visibility.
                    }
                    catch 
                    { 
                        // Ignore race conditions on exit
                    }
                }, null);
            };

            service.OnBlockOccurred += (title, reason) =>
            {
                uiContext?.Post(_ =>
                {
                    if (title != null)
                    {
                        itemLastBlock.Text = $"Ostatnia blokada: {title}";
                        itemUndo.Text = $"↩️ Cofnij blokadę ({reason})";
                        itemLastBlock.Visible = true;
                        itemUndo.Visible = true;
                    }
                    else
                    {
                        itemLastBlock.Visible = false;
                        itemUndo.Visible = false;
                    }
                }, null);
            };

            hotkeyManager.OnWhitelistPressed += () => service.ToggleCurrentWhitelist();
            hotkeyManager.OnBlacklistPressed += () => service.ToggleCurrentBlacklist();
            hotkeyManager.OnUndoPressed += () => service.UndoLastBlock();
            hotkeyManager.OnExitPressed += () => 
            {
                cts.Cancel();
                Application.Exit();
            };
            hotkeyManager.OnReloadConfigPressed += async () => 
            {
                await service.ReloadConfigAsync();
                trayIcon.ShowBalloonTip(1000, "Spotify Ad Blocker", "Konfiguracja przeładowana", ToolTipIcon.Info);
            };

            // 6. Start Background Service
            _ = Task.Run(async () => 
            {
                try
                {
                    await service.RunAsync(cts.Token);
                }
                catch (Exception ex)
                {
                    Logger.LogError(ex);
                    Application.Exit(); 
                }
            }, cts.Token);

            // 7. Start UI Loop
            Application.Run();
        }
        catch (Exception ex)
        {
            Logger.LogError(ex);
            MessageBox.Show($"Critical Error: {ex.Message}", "Spotify Ad Blocker Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (config != null && config.Sound_AppEvents.Enabled) 
            {
                AdBlockerService.PlayStopSound();
            }
            trayIcon?.Dispose();
            cts.Cancel();
        }
    }
}
