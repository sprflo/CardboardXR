// PhotoKit and Files for the Photos demo. PhotosNative.cs is the C# side; PhotosDemo talks to that.
//
// The plugin lists the user's image assets (local identifiers), writes thumbnails and full-sized
// copies to the cache as JPEG, imports pictures picked from the Files app into
// Documents/Photos, and sends the results back with UnitySendMessage to the PhotosBridge object.
// Frameworks: Photos, PhotosUI, UniformTypeIdentifiers, ImageIO (see IosPhotos.cs).
// The methods below are callable from Unity's iOS player; the bridge methods are called by name
// with UnitySendMessage, so their names must match PhotosBridge.cs.

#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <Photos/Photos.h>
#import <PhotosUI/PhotosUI.h>
#import <UniformTypeIdentifiers/UniformTypeIdentifiers.h>
#import <ImageIO/ImageIO.h>
#include <dispatch/dispatch.h>
#include <math.h>

extern "C" void UnitySendMessage(const char *objectName, const char *methodName, const char *message);

static NSMutableArray *sIdentifiers = nil;
static NSString *sCurrentIdentifier = nil;
static NSString *sPickerCallback = nil;

@class CardboardXRPhotoPickerDelegate;

static NSString *CRString(const char *value)
{
    return value != NULL ? [NSString stringWithUTF8String:value] : @"";
}

static void CRSend(NSString *callbackObject, NSString *method, NSString *message)
{
    if (callbackObject.length == 0 || method.length == 0 || message == nil)
        return;
    dispatch_async(dispatch_get_main_queue(), ^{
        UnitySendMessage(callbackObject.UTF8String, method.UTF8String, message.UTF8String);
    });
}

static NSString *CRJSONString(NSDictionary *dictionary)
{
    NSError *error = nil;
    NSData *data = [NSJSONSerialization dataWithJSONObject:dictionary options:0 error:&error];
    if (data == nil)
        return @"{}";
    return [[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding];
}

static void CRSendPhotoResult(NSString *callbackObject, NSString *method, NSString *identifier,
                              NSString *path, NSString *error)
{
    NSDictionary *result = @{
        @"id": identifier != nil ? identifier : @"",
        @"path": path != nil ? path : @"",
        @"error": error != nil ? error : @"",
    };
    CRSend(callbackObject, method, CRJSONString(result));
}

static void CRSendImportResult(NSString *callbackObject, NSInteger imported, NSInteger failed)
{
    NSDictionary *result = @{ @"imported": @(imported), @"failed": @(failed) };
    CRSend(callbackObject, @"OnPhotoFilesImported", CRJSONString(result));
}

static BOOL CREnsureDirectory(NSString *path)
{
    return [[NSFileManager defaultManager] createDirectoryAtPath:path
                                     withIntermediateDirectories:YES
                                                      attributes:nil
                                                           error:nil];
}

static NSString *CRDocumentsDirectory(void)
{
    return NSSearchPathForDirectoriesInDomains(NSDocumentDirectory, NSUserDomainMask, YES).firstObject;
}

static NSString *CRPhotosDirectory(void)
{
    return [CRDocumentsDirectory() stringByAppendingPathComponent:@"Photos"];
}

static NSString *CRThumbsDirectory(void)
{
    return [CRPhotosDirectory() stringByAppendingPathComponent:@".thumbs"];
}

static NSString *CRCacheDirectory(void)
{
    NSString *caches = NSSearchPathForDirectoriesInDomains(NSCachesDirectory, NSUserDomainMask, YES).firstObject;
    return [caches stringByAppendingPathComponent:@"CardboardXRPhotos"];
}

static NSString *CRFileKey(NSString *identifier)
{
    NSCharacterSet *bad = [NSCharacterSet characterSetWithCharactersInString:@"/:\\"];
    return [[identifier componentsSeparatedByCharactersInSet:bad] componentsJoinedByString:@"_"];
}

static NSString *CRCachePath(NSString *identifier, int maxDimension, BOOL thumbnail)
{
    NSString *key = CRFileKey(identifier);
    NSString *name = [NSString stringWithFormat:@"%@_%@_%d.jpg", thumbnail ? @"thumb" : @"full", key, maxDimension];
    return [CRCacheDirectory() stringByAppendingPathComponent:name];
}

// The image with its orientation baked in (UIImage's drawInRect applies it), scaled down to fit
// maxDimension x maxDimension. PhotoKit's request is asked for that size too, but a UIImage's points
// and pixels can differ by its scale, and the JPEG we write should be upright for Unity's loader.
static UIImage *CRNormalizedImage(UIImage *image, NSUInteger maxDimension)
{
    if (image == nil)
        return nil;
    CGFloat width = image.size.width;
    CGFloat height = image.size.height;
    if (width <= 0.0f || height <= 0.0f)
        return nil;
    CGFloat maxSide = MAX(width, height);
    CGFloat factor = maxSide > (CGFloat)maxDimension ? (CGFloat)maxDimension / maxSide : 1.0f;
    if (factor >= 1.0f && image.imageOrientation == UIImageOrientationUp)
        return image;

    CGSize target = CGSizeMake(floor(width * factor), floor(height * factor));
    CGFloat scale = factor < 1.0f ? 1.0f : image.scale;
    UIGraphicsBeginImageContextWithOptions(target, NO, scale);
    [image drawInRect:CGRectMake(0.0f, 0.0f, target.width, target.height)];
    UIImage *result = UIGraphicsGetImageFromCurrentImageContext();
    UIGraphicsEndImageContext();
    return result;
}

static BOOL CRWriteJPEG(UIImage *image, NSString *path)
{
    if (image == nil || path.length == 0)
        return NO;
    NSData *data = UIImageJPEGRepresentation(image, 0.9f);
    if (data == nil)
        return NO;
    return [data writeToFile:path atomically:YES];
}

// One CGImageSource-sized picture from a file URL, with orientation applied by ImageIO. Used by the
// Files import; Photos from PhotoKit go through PHImageManager instead.
static BOOL CRWriteResizedImageFromURL(NSURL *url, NSString *path, NSUInteger maxDimension, float quality)
{
    CGImageSourceRef source = CGImageSourceCreateWithURL((__bridge CFURLRef)url, NULL);
    if (source == NULL)
        return NO;
    NSDictionary *options = @{
        (__bridge NSString *)kCGImageSourceCreateThumbnailFromImageAlways: @YES,
        (__bridge NSString *)kCGImageSourceCreateThumbnailWithTransform: @YES,
        (__bridge NSString *)kCGImageSourceThumbnailMaxPixelSize: @(maxDimension),
    };
    CGImageRef imageRef = CGImageSourceCreateThumbnailAtIndex(source, 0, (__bridge CFDictionaryRef)options);
    CFRelease(source);
    if (imageRef == NULL)
        return NO;
    UIImage *image = [UIImage imageWithCGImage:imageRef];
    CGImageRelease(imageRef);
    NSData *data = UIImageJPEGRepresentation(image, quality);
    if (data == nil)
        return NO;
    return [data writeToFile:path atomically:YES];
}

static void CRImportPickedFiles(NSArray<NSURL *> *urls, NSString *callbackObject)
{
    if (urls.count == 0)
    {
        CRSendImportResult(callbackObject, 0, 0);
        return;
    }

    dispatch_async(dispatch_get_global_queue(DISPATCH_QUEUE_PRIORITY_DEFAULT, 0), ^{
        NSString *photos = CRPhotosDirectory();
        NSString *thumbs = CRThumbsDirectory();
        CREnsureDirectory(photos);
        CREnsureDirectory(thumbs);
        NSInteger imported = 0;
        NSInteger failed = 0;
        for (NSURL *url in urls)
        {
            @autoreleasepool
            {
                BOOL accessed = [url startAccessingSecurityScopedResource];
                NSString *name = [[NSUUID UUID].UUIDString stringByAppendingString:@".jpg"];
                NSString *mainPath = [photos stringByAppendingPathComponent:name];
                NSString *thumbPath = [thumbs stringByAppendingPathComponent:name];
                BOOL mainWritten = CRWriteResizedImageFromURL(url, mainPath, 2048, 0.92f);
                if (mainWritten)
                {
                    CRWriteResizedImageFromURL(url, thumbPath, 512, 0.85f);
                    imported++;
                }
                else
                {
                    failed++;
                }
                if (accessed)
                    [url stopAccessingSecurityScopedResource];
            }
        }
        CRSendImportResult(callbackObject, imported, failed);
    });
}

// The view controller that can present a system screen from inside Unity.
static UIViewController *CRTopViewController(void)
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

@interface CardboardXRPhotoPickerDelegate : NSObject <UIDocumentPickerDelegate>
@end

@implementation CardboardXRPhotoPickerDelegate

- (void)documentPicker:(UIDocumentPickerViewController *)controller didPickDocumentsAtURLs:(NSArray<NSURL *> *)urls
{
    CRImportPickedFiles(urls, sPickerCallback);
}

- (void)documentPickerWasCancelled:(UIDocumentPickerViewController *)controller
{
    CRSendImportResult(sPickerCallback, 0, 0);
}

@end

static CardboardXRPhotoPickerDelegate *sPickerDelegate = nil;

static void CRPresentFilePicker(NSString *callbackObject)
{
    UIViewController *controller = CRTopViewController();
    if (controller == nil)
    {
        CRSendImportResult(callbackObject, 0, 0);
        return;
    }
    if (sPickerDelegate == nil)
        sPickerDelegate = [[CardboardXRPhotoPickerDelegate alloc] init];
    sPickerCallback = [callbackObject copy];

    UIDocumentPickerViewController *picker =
        [[UIDocumentPickerViewController alloc] initForOpeningContentTypes:@[UTTypeImage] asCopy:YES];
    picker.delegate = sPickerDelegate;
    picker.allowsMultipleSelection = YES;
    [controller presentViewController:picker animated:YES completion:nil];
}

static void CRSendAuthorization(NSString *callbackObject, PHAuthorizationStatus status)
{
    CRSend(callbackObject, @"OnPhotoAuthorization", [NSString stringWithFormat:@"%d", (int)status]);
}

static void CRRequestImageForAsset(PHAsset *asset, NSString *identifier, int maxDimension,
                                   NSString *callbackObject, NSString *method, BOOL thumbnail)
{
    NSString *cachePath = CRCachePath(identifier, maxDimension, thumbnail);
    CREnsureDirectory(CRCacheDirectory());

    if ([[NSFileManager defaultManager] fileExistsAtPath:cachePath])
    {
        CRSendPhotoResult(callbackObject, method, identifier, cachePath, @"");
        return;
    }

    PHImageRequestOptions *options = [[PHImageRequestOptions alloc] init];
    options.deliveryMode = thumbnail
        ? PHImageRequestOptionsDeliveryModeOpportunistic
        : PHImageRequestOptionsDeliveryModeHighQualityFormat;
    options.resizeMode = PHImageRequestOptionsResizeModeFast;
    options.networkAccessAllowed = YES;
    options.version = PHImageRequestOptionsVersionCurrent;

    CGSize size = CGSizeMake((CGFloat)maxDimension, (CGFloat)maxDimension);
    [[PHImageManager defaultManager] requestImageForAsset:asset
                                                targetSize:size
                                               contentMode:PHImageContentModeAspectFit
                                                   options:options
                                             resultHandler:^(UIImage *image, NSDictionary *info) {
        if ([info[PHImageResultIsDegradedKey] boolValue])
            return;
        if ([info[PHImageCancelledKey] boolValue])
            return;
        NSError *error = info[PHImageErrorKey];
        if (image == nil)
        {
            CRSendPhotoResult(callbackObject, method, identifier, @"",
                              error != nil ? error.localizedDescription : @"No image");
            return;
        }
        UIImage *normalized = CRNormalizedImage(image, (NSUInteger)maxDimension);
        if (normalized == nil || !CRWriteJPEG(normalized, cachePath))
        {
            CRSendPhotoResult(callbackObject, method, identifier, @"", @"Couldn't save image");
            return;
        }
        CRSendPhotoResult(callbackObject, method, identifier, cachePath, @"");
    }];
}

extern "C" int CardboardXRPhotos_AuthorizationStatus()
{
    return (int)[PHPhotoLibrary authorizationStatusForAccessLevel:PHAccessLevelReadWrite];
}

extern "C" void CardboardXRPhotos_RequestAuthorization(const char *callbackObject)
{
    NSString *callback = CRString(callbackObject);
    dispatch_async(dispatch_get_main_queue(), ^{
        [PHPhotoLibrary requestAuthorizationForAccessLevel:PHAccessLevelReadWrite
            handler:^(PHAuthorizationStatus status) {
                CRSendAuthorization(callback, status);
            }];
    });
}

extern "C" int CardboardXRPhotos_Refresh()
{
    PHAuthorizationStatus status = [PHPhotoLibrary authorizationStatusForAccessLevel:PHAccessLevelReadWrite];
    if (status != PHAuthorizationStatusAuthorized && status != PHAuthorizationStatusLimited)
    {
        sIdentifiers = [[NSMutableArray alloc] init];
        return 0;
    }

    PHFetchOptions *options = [[PHFetchOptions alloc] init];
    options.sortDescriptors = @[[NSSortDescriptor sortDescriptorWithKey:@"creationDate" ascending:NO]];
    options.predicate = [NSPredicate predicateWithFormat:@"mediaType == %d", (int)PHAssetMediaTypeImage];
    PHFetchResult<PHAsset *> *assets = [PHAsset fetchAssetsWithOptions:options];
    NSMutableArray *identifiers = [[NSMutableArray alloc] init];
    for (PHAsset *asset in assets)
        [identifiers addObject:asset.localIdentifier];
    sIdentifiers = identifiers;
    return (int)identifiers.count;
}

extern "C" int CardboardXRPhotos_AssetCount()
{
    return sIdentifiers != nil ? (int)sIdentifiers.count : 0;
}

extern "C" const char *CardboardXRPhotos_AssetIdentifier(int index)
{
    if (sIdentifiers == nil || index < 0 || index >= (int)sIdentifiers.count)
        return NULL;
    sCurrentIdentifier = [sIdentifiers[index] copy];
    return sCurrentIdentifier.UTF8String;
}

extern "C" void CardboardXRPhotos_RequestThumbnail(const char *identifier, int maxDimension, const char *callbackObject)
{
    NSString *localIdentifier = CRString(identifier);
    PHAsset *asset = [PHAsset fetchAssetsWithLocalIdentifiers:@[localIdentifier] options:nil].firstObject;
    if (asset == nil)
    {
        CRSendPhotoResult(CRString(callbackObject), @"OnPhotoThumbnail", localIdentifier, @"", @"Photo not found");
        return;
    }
    CRRequestImageForAsset(asset, localIdentifier, maxDimension, CRString(callbackObject), @"OnPhotoThumbnail", YES);
}

extern "C" void CardboardXRPhotos_RequestImage(const char *identifier, int maxDimension, const char *callbackObject)
{
    NSString *localIdentifier = CRString(identifier);
    PHAsset *asset = [PHAsset fetchAssetsWithLocalIdentifiers:@[localIdentifier] options:nil].firstObject;
    if (asset == nil)
    {
        CRSendPhotoResult(CRString(callbackObject), @"OnPhotoImage", localIdentifier, @"", @"Photo not found");
        return;
    }
    CRRequestImageForAsset(asset, localIdentifier, maxDimension, CRString(callbackObject), @"OnPhotoImage", NO);
}

extern "C" void CardboardXRPhotos_OpenFilePicker(const char *callbackObject)
{
    NSString *callback = CRString(callbackObject);
    dispatch_async(dispatch_get_main_queue(), ^{
        CRPresentFilePicker(callback);
    });
}

extern "C" void CardboardXRPhotos_PresentLimitedPicker()
{
    dispatch_async(dispatch_get_main_queue(), ^{
        UIViewController *controller = CRTopViewController();
        if (controller != nil)
            [[PHPhotoLibrary sharedPhotoLibrary] presentLimitedLibraryPickerFromViewController:controller];
    });
}

extern "C" void CardboardXRPhotos_OpenSettings()
{
    dispatch_async(dispatch_get_main_queue(), ^{
        NSURL *url = [NSURL URLWithString:UIApplicationOpenSettingsURLString];
        if (url != nil)
            [[UIApplication sharedApplication] openURL:url options:@{} completionHandler:nil];
    });
}
