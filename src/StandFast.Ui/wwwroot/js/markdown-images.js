// Images in markdown: shrinks a picked, pasted, or dropped image in the browser to the stored limits, then hands it to Blazor, which saves it and returns its address.
// The options come from MarkdownEditor.razor and carry markdownImageMaxBytes, markdownImageMaxDimension, contentTypes, shrunkContentType, shrunkFallbackContentType,
// altText, uploadMethodName and notCopiedMethodName.

const imageTypePrefix = 'image/';
const encodeQuality = 0.85;
// Each pass that still comes out too large shrinks the image by this factor, up to this many passes, after which the image is refused.
const shrinkFactor = 0.75;
const maxShrinkPasses = 6;
// Painted under a format with no transparency, so transparent areas come out white rather than black.
const opaqueBackground = '#ffffff';

export const isImage = (file) => file.type.startsWith(imageTypePrefix);

const encode = (bitmap, width, height, type, opaque) => new Promise((resolve) => {
    const canvas = document.createElement('canvas');
    canvas.width = width;
    canvas.height = height;
    const context = canvas.getContext('2d');
    if (opaque) {
        context.fillStyle = opaqueBackground;
        context.fillRect(0, 0, width, height);
    }
    context.drawImage(bitmap, 0, 0, width, height);
    canvas.toBlob(resolve, type, encodeQuality);
});

// The file itself when it is already a stored format within the limits, otherwise a shrunk copy, or null when it cannot be read or made small enough.
async function shrink(file, options) {
    let bitmap;
    try {
        bitmap = await createImageBitmap(file);
    } catch {
        return null;
    }

    try {
        const longestSide = Math.max(bitmap.width, bitmap.height);
        if (longestSide <= options.markdownImageMaxDimension && file.size <= options.markdownImageMaxBytes && options.contentTypes.includes(file.type)) {
            return file;
        }

        let scale = Math.min(1, options.markdownImageMaxDimension / longestSide);
        for (let pass = 0; pass < maxShrinkPasses; pass++, scale *= shrinkFactor) {
            const width = Math.max(1, Math.round(bitmap.width * scale));
            const height = Math.max(1, Math.round(bitmap.height * scale));
            // A browser that cannot write the preferred format silently writes PNG instead, so the result's type says which happened.
            let blob = await encode(bitmap, width, height, options.shrunkContentType, false);
            if (blob?.type !== options.shrunkContentType) {
                blob = await encode(bitmap, width, height, options.shrunkFallbackContentType, true);
            }
            if (blob && blob.size <= options.markdownImageMaxBytes) {
                return blob;
            }
        }
        return null;
    } finally {
        bitmap.close();
    }
}

// Resolves to the saved image's address, or null when it was not saved. Blazor tells the user why, including when the file could not be used.
export async function upload(file, options, dotNetReference) {
    const image = await shrink(file, options);
    return image
        ? dotNetReference.invokeMethodAsync(options.uploadMethodName, DotNet.createJSStreamReference(image), image.type)
        : dotNetReference.invokeMethodAsync(options.uploadMethodName, null, null);
}

// Opens the file picker and resolves to the saved image's address, or null when the user cancels or the image was not saved.
export function pick(options, dotNetReference) {
    return new Promise((resolve) => {
        const input = document.createElement('input');
        input.type = 'file';
        input.accept = `${imageTypePrefix}*`;
        input.addEventListener('change', () => resolve(input.files?.length ? upload(input.files[0], options, dotNetReference) : null), { once: true });
        input.addEventListener('cancel', () => resolve(null), { once: true });
        input.click();
    });
}
