using Foundation;
using UIKit;
using Microsoft.Maui;

namespace BoardgameTracker.App;

[Register("SceneDelegate")]
public class SceneDelegate : MauiUISceneDelegate
{
#if LIVE_ACTIVITY
    public override void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions) {
        Forward(connectionOptions.UrlContexts);
        base.WillConnect(scene, session, connectionOptions);
    }

    [Export("scene:openURLContexts:")]
    public void OpenUrlContexts(UIScene scene, NSSet<UIOpenUrlContext> urlContexts)
        => Forward(urlContexts);

    private static void Forward(NSSet<UIOpenUrlContext>? contexts) {
        if (contexts is null || contexts.Count == 0)
            return;

        foreach (var context in contexts) {
            if (context?.Url is { Scheme: "boardgametracker", Host: "live" } url
                && Guid.TryParseExact(url.LastPathComponent, "D", out Guid id)
                && Microsoft.Maui.Controls.Application.Current is App app) {
                app.OpenLiveGame(id);
                return;
            }
        }
    }
#endif
}
