#import <UserMessagingPlatform/UserMessagingPlatform.h>

typedef void (*UMPCallback)(const char *error);

static void SorollaUMP_Complete(UMPCallback callback, NSError *error) {
    if (!callback) return;
    dispatch_async(dispatch_get_main_queue(), ^{
        callback(error ? error.localizedDescription.UTF8String : NULL);
    });
}

extern "C" {

void _SorollaUMP_Gather(UMPCallback callback) {
    UMPRequestParameters *parameters = [[UMPRequestParameters alloc] init];
    [UMPConsentInformation.sharedInstance requestConsentInfoUpdateWithParameters:parameters
                                                               completionHandler:^(NSError *updateError) {
        if (updateError) {
            SorollaUMP_Complete(callback, updateError);
            return;
        }
        dispatch_async(dispatch_get_main_queue(), ^{
            [UMPConsentForm loadAndPresentIfRequiredFromViewController:nil
                                                     completionHandler:^(NSError *formError) {
                SorollaUMP_Complete(callback, formError);
            }];
        });
    }];
}

int _SorollaUMP_PrivacyOptionsRequired() {
    return UMPConsentInformation.sharedInstance.privacyOptionsRequirementStatus
        == UMPPrivacyOptionsRequirementStatusRequired ? 1 : 0;
}

void _SorollaUMP_ShowPrivacyOptions(UMPCallback callback) {
    [UMPConsentForm presentPrivacyOptionsFormFromViewController:nil
                                              completionHandler:^(NSError *error) {
        SorollaUMP_Complete(callback, error);
    }];
}

}
