#import <MultipeerConnectivity/MultipeerConnectivity.h>

// The one method of Unity's sample MultipeerDelegate that is called from here. It is declared again, rather than
// importing the sample's header, so this file does not depend on where Unity puts that header in the Xcode project.
@interface MultipeerDelegate : NSObject
- (nullable NSError*)sendToAllPeers:(nonnull NSData*)data withMode:(MCSessionSendDataMode)mode;
@end

// The sample's own UnityMC_Delegate_sendToAllPeers takes four arguments, but its C# side passes three, so the send mode
// it uses is whatever was left in a register. This one always sends reliably. The result is a retained NSError, or nil.
void* CreatureHunt_sendReliable(void* self, void* nsdata)
{
    MultipeerDelegate* delegate = (__bridge MultipeerDelegate*)self;
    NSData* data = (__bridge NSData*)nsdata;
    NSError* error = [delegate sendToAllPeers:data withMode:MCSessionSendDataModeReliable];
    return (__bridge_retained void*)error;
}
