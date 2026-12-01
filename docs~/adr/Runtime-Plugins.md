# Runtime/Plugins

Why the code is the way it is, kept word for word from the comments that said it.

## Governs: Runtime/Plugins/iOS/SorollaUMP.mm (_SorollaUMP_Gather.requestConsentInfoUpdateWithParameters.dispatch_get_main_queue)

The header requires the main queue for the form call but names no queue for this handler.
