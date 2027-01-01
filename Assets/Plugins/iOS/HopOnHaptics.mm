#import <UIKit/UIKit.h>

// The order of Haptics.Kind: light, medium, success.
extern "C" void HopOnHaptic(int kind)
{
    static UIImpactFeedbackGenerator *light = nil;
    static UIImpactFeedbackGenerator *medium = nil;
    static UINotificationFeedbackGenerator *news = nil;
    if (light == nil)
    {
        light = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
        medium = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
        news = [[UINotificationFeedbackGenerator alloc] init];
    }
    if (kind < 2)
    {
        UIImpactFeedbackGenerator *impact = kind == 0 ? light : medium;
        [impact impactOccurred];
        [impact prepare];
        return;
    }
    [news notificationOccurred:UINotificationFeedbackTypeSuccess];
    [news prepare];
}
