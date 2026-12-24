// One small UIKit bridge for PC Screen: a text-field alert for the PC's network address, and the
// app's Settings page (Local Network permission). The video receiver itself is C# sockets in
// ScreenStreamClient; this file has no screen-capture or decoder code.
#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#include <dispatch/dispatch.h>

extern "C" void UnitySendMessage(const char *objectName, const char *methodName, const char *message);

static BOOL sHostPromptOpen = NO;

static NSString *CRStreamString(const char *value)
{
    return value != NULL ? [NSString stringWithUTF8String:value] : @"";
}

static UIViewController *CRStreamTopViewController(void)
{
    UIWindow *window = nil;
    for (UIScene *scene in UIApplication.sharedApplication.connectedScenes)
    {
        if (![scene isKindOfClass:[UIWindowScene class]])
            continue;
        UIWindowScene *windowScene = (UIWindowScene *)scene;
        for (UIWindow *candidate in windowScene.windows)
        {
            if (candidate.isKeyWindow)
            {
                window = candidate;
                break;
            }
        }
        if (window != nil)
            break;
    }
    if (window == nil)
        window = UIApplication.sharedApplication.windows.firstObject;
    UIViewController *controller = window.rootViewController;
    while (controller.presentedViewController != nil)
        controller = controller.presentedViewController;
    return controller;
}

extern "C" void CardboardXRStream_AskHost(const char *callbackObject, const char *currentHost)
{
    NSString *callback = CRStreamString(callbackObject);
    NSString *current = CRStreamString(currentHost);
    dispatch_async(dispatch_get_main_queue(), ^{
        if (sHostPromptOpen)
            return;
        UIViewController *controller = CRStreamTopViewController();
        if (controller == nil)
            return;

        UIAlertController *alert = [UIAlertController
            alertControllerWithTitle:@"PC Screen"
                             message:@"Enter the IP address shown by CardboardXR Screen on your PC (port 9090)."
                      preferredStyle:UIAlertControllerStyleAlert];
        [alert addTextFieldWithConfigurationHandler:^(UITextField *field) {
            field.placeholder = @"192.168.1.23";
            field.text = current;
            field.clearButtonMode = UITextFieldViewModeWhileEditing;
            field.keyboardType = UIKeyboardTypeNumbersAndPunctuation;
            field.autocapitalizationType = UITextAutocapitalizationTypeNone;
            field.autocorrectionType = UITextAutocorrectionTypeNo;
        }];
        [alert addAction:[UIAlertAction actionWithTitle:@"Cancel"
                                                  style:UIAlertActionStyleCancel
                                                handler:^(UIAlertAction *action) {
            sHostPromptOpen = NO;
        }]];
        [alert addAction:[UIAlertAction actionWithTitle:@"Connect"
                                                  style:UIAlertActionStyleDefault
                                                handler:^(UIAlertAction *action) {
            sHostPromptOpen = NO;
            NSString *host = [alert.textFields.firstObject.text
                stringByTrimmingCharactersInSet:[NSCharacterSet whitespaceAndNewlineCharacterSet]];
            if (host.length == 0)
                return;
            UnitySendMessage(callback.UTF8String, "OnScreenHostEntered", host.UTF8String);
        }]];
        sHostPromptOpen = YES;
        [controller presentViewController:alert animated:YES completion:nil];
    });
}

extern "C" void CardboardXRStream_OpenSettings(void)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        NSURL *url = [NSURL URLWithString:UIApplicationOpenSettingsURLString];
        if (url != nil)
            [[UIApplication sharedApplication] openURL:url options:@{} completionHandler:nil];
    });
}
