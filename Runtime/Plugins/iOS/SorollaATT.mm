#import <AppTrackingTransparency/AppTrackingTransparency.h>

typedef void (*ATTCallback)(int status);

extern "C" {

int _SorollaATT_GetStatus() {
    if (@available(iOS 14, *)) {
        return (int)[ATTrackingManager trackingAuthorizationStatus];
    }
    return 3;
}

void _SorollaATT_RequestAuthorization(ATTCallback callback) {
    if (@available(iOS 14, *)) {
        [ATTrackingManager requestTrackingAuthorizationWithCompletionHandler:^(ATTrackingManagerAuthorizationStatus status) {
            if (callback) {
                dispatch_async(dispatch_get_main_queue(), ^{
                    callback((int)status);
                });
            }
        }];
    } else {
        if (callback) {
            callback(3);
        }
    }
}

}
