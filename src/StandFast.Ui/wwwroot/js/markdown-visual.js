// Formatted (visual) markdown editing on Milkdown. Blazor owns the text: the editor reports every change it makes, and Blazor pushes back only text it changed itself.
import * as Milkdown from '../lib/milkdown/milkdown.js';
import * as Images from './markdown-images.js';

const editors = new Map();

// The read-only rendering (MarkdownRenderer) shows every line break and every blank line as typed, so the visual editor parses and writes markdown the same way:
// a line break is a line break, each blank line is one empty paragraph, and consecutive one-line blocks sit on adjacent source lines.
const containerTypes = new Set(['list', 'blockquote', 'table']);
const spacedParentTypes = new Set(['root', 'blockquote']);
const firstListNumber = 1;
const lineBreakPattern = /[\t ]*\r?\n/;
const emptyLinePlaceholderPattern = /^<br\s*\/?\s*>$/i;
const bareUrlPattern = /^(?:https?:\/\/|mailto:)\S+$/i;
const trailingWhitespacePattern = /\s+$/;
const nodeTypes = { blockquote: 'blockquote', bulletList: 'bullet_list', heading: 'heading', listItem: 'list_item', orderedList: 'ordered_list' };

const isEmptyLine = (node) => node.type === 'paragraph'
    && (node.children.length === 0 || (node.children.length === 1 && node.children[0].type === 'html' && emptyLinePlaceholderPattern.test(node.children[0].value.trim())));

// Whether markdown needs a blank line between two blocks to keep them apart: lists, quotes and tables absorb the line after them, and a table or a list numbered from
// anything but 1 cannot start straight after a paragraph. Such a blank line is structural, so the editor shows it as spacing rather than as an empty paragraph.
const needsSeparator = (left, right) => !isEmptyLine(left)
    && (containerTypes.has(left.type) || right.type === 'table' || (right.type === 'list' && right.ordered && (right.start ?? firstListNumber) !== firstListNumber));

const emptyParagraph = () => ({ type: 'paragraph', children: [] });

const splitLines = (text) => text.value.split(lineBreakPattern).flatMap((value, index) => [...(index === 0 ? [] : [{ type: 'break' }]), ...(value === '' ? [] : [{ type: 'text', value }])]);

// One paragraph per line, so block formatting such as a heading or a list applies to the line it is on, as it does in the markdown source.
const paragraphPerLine = (paragraph) => paragraph.children.reduce((lines, child) => {
    if (child.type === 'break') {
        lines.push(emptyParagraph());
    } else {
        lines.at(-1).children.push(child);
    }
    return lines;
}, [emptyParagraph()]);

// Parsing: every line break becomes a hard break, which is a new paragraph outside lists, and every blank line that is not structural becomes an empty paragraph,
// counted from the source positions.
const lineModelPlugin = () => (tree) => {
    const visit = (node) => {
        if (node.type === 'break' && node.data) {
            delete node.data.isInline;
        }
        if (!node.children) {
            return;
        }
        node.children = node.children.flatMap((child) => child.type === 'text' && lineBreakPattern.test(child.value) ? splitLines(child) : [child]);
        node.children.forEach(visit);
        if (!spacedParentTypes.has(node.type)) {
            return;
        }
        node.children = node.children.flatMap((child, index) => {
            const previous = node.children[index - 1];
            const blankLines = previous?.position && child.position ? child.position.start.line - previous.position.end.line - 1 : 0;
            const emptyLines = Math.max(0, previous && needsSeparator(previous, child) ? blankLines - 1 : blankLines);
            return [...Array.from({ length: emptyLines }, emptyParagraph), ...(child.type === 'paragraph' ? paragraphPerLine(child) : [child])];
        });
    };
    visit(tree);
};

// Writing: the reverse of lineModelPlugin. 0 puts the next block on the following line; undefined leaves the blank line markdown would otherwise use.
const joinBlocks = (left, right, parent) => spacedParentTypes.has(parent.type) && !needsSeparator(left, right) ? 0 : undefined;

const isBareUrl = (node) => !node.title && node.children.length === 1 && node.children[0].type === 'text' && node.children[0].value === node.url && bareUrlPattern.test(node.url);

const configure = (entry, italicMarker) => (ctx) => {
    ctx.update(Milkdown.remarkPluginsCtx, (plugins) => [...plugins, { plugin: lineModelPlugin, options: {} }]);
    ctx.update(Milkdown.remarkStringifyOptionsCtx, (options) => ({
        ...options,
        bullet: '-',
        emphasis: italicMarker,
        rule: '*',
        listItemIndent: 'one',
        join: [...(options.join ?? []), joinBlocks],
        handlers: {
            ...options.handlers,
            break: () => '\n',
            html: (node) => emptyLinePlaceholderPattern.test(node.value.trim()) ? '' : node.value,
            // A URL typed as plain text stays plain text, which the read-only rendering links on its own.
            link: (node, parent, state, info) => isBareUrl(node) ? node.url : Milkdown.defaultHandlers.link(node, parent, state, info)
        }
    }));
    ctx.update(Milkdown.editorViewOptionsCtx, (options) => ({ ...options, attributes: { class: 'standfast-markdown' } }));
    // Pasted or dropped images are saved through Blazor where the box allows images. Elsewhere they would only ever link to this browser's memory, so they are ignored.
    ctx.update(Milkdown.uploadConfig.key, (options) => ({ ...options, enableHtmlFileUploader: false, uploader: entry.images ? uploadImages(entry) : async () => [] }));
    ctx.update(Milkdown.prosePluginsCtx, (plugins) => [...plugins, changePlugin(entry), emptyLineDeletePlugin(), pastedImagePlugin(entry)]);
};

const imageNode = (schema, src, alt) => schema.nodes.image.create({ src, alt });

// Saves each image among the files, in order, and returns the image nodes to insert. One that fails is left out; Blazor has already said why.
const uploadImages = (entry) => async (files, schema) => {
    const nodes = [];
    for (const file of Array.from(files).filter(Images.isImage)) {
        const src = await Images.upload(file, entry.images, entry.dotNetReference).catch(() => null);
        if (src) {
            nodes.push(imageNode(schema, src, entry.images.altText));
        }
    }
    return nodes;
};

const imageType = 'image';

// An image already served by the app, such as one copied from other notes. Its address is kept without the host, so it works in every environment.
const isAppImage = (src) => {
    try {
        return new URL(src, location.href).origin === location.origin;
    } catch {
        return false;
    }
};

const appAddress = (src) => {
    const url = new URL(src, location.href);
    return `${url.pathname}${url.search}`;
};

// Copied web content holding nothing but images, which is what a browser's Copy image puts on the clipboard alongside the image file itself.
const isImageOnlyHtml = (html) => {
    const body = new DOMParser().parseFromString(html, 'text/html').body;
    return body.textContent.trim() === '' && body.querySelector('img') !== null;
};

const insertNodes = (view, nodes) => {
    const transaction = view.state.tr;
    nodes.forEach((node) => transaction.replaceSelectionWith(node));
    view.dispatch(transaction.scrollIntoView());
};

// Every image node with the address, pointed at the saved copy, or removed when no copy could be saved.
const replaceImages = (view, src, savedSrc) => {
    const positions = [];
    view.state.doc.descendants((node, position) => {
        if (node.type.name === imageType && node.attrs.src === src) {
            positions.push(position);
        }
    });
    if (positions.length === 0) {
        return;
    }
    const transaction = view.state.tr;
    positions.reverse().forEach((position) => {
        const node = transaction.doc.nodeAt(position);
        if (savedSrc) {
            transaction.setNodeMarkup(position, undefined, { ...node.attrs, src: savedSrc });
        } else {
            transaction.delete(position, position + node.nodeSize);
        }
    });
    view.dispatch(transaction);
};

// Saves a copy of an image pasted or dropped from elsewhere, read by its address, then points its nodes at the copy. Most sites refuse to let another
// page read their images, in which case the image is removed and Blazor tells the user to save it and add it with the image button.
const copyIntoApp = async (entry, src) => {
    let image = null;
    try {
        const response = await fetch(src);
        image = response.ok ? await response.blob() : null;
    } catch {
        image = null;
    }
    let savedSrc = null;
    if (image) {
        savedSrc = await Images.upload(image, entry.images, entry.dotNetReference).catch(() => null);
    } else {
        entry.dotNetReference.invokeMethodAsync(entry.images.notCopiedMethodName);
    }
    if (editors.get(entry.elementId) === entry) {
        replaceImages(viewOf(entry), src, savedSrc);
    }
};

const imageSources = (doc) => {
    const sources = new Set();
    doc.descendants((node) => {
        if (node.type.name === imageType) {
            sources.add(node.attrs.src);
        }
    });
    return sources;
};

// Pasted and dropped images must live in the app, so notes never depend on another site, or on another page's memory, keeping them. Where the box allows
// images, an image-only paste saves the image file from the clipboard, and any other image added by an edit is copied in by its address. Where it does not,
// images added by an edit are left out. Images the text already held, or that Blazor set, are left alone.
const pastedImagePlugin = (entry) => new Milkdown.Plugin({
    props: {
        // Runs before the editor's own paste handling, which would otherwise insert the copied web content's image, pointing at the site it came from.
        handleDOMEvents: {
            paste: (view, event) => {
                const files = Array.from(event.clipboardData?.files ?? []).filter(Images.isImage);
                const html = event.clipboardData?.getData('text/html');
                if (!entry.images || files.length === 0 || (html && !isImageOnlyHtml(html))) {
                    return false;
                }
                event.preventDefault();
                uploadImages(entry)(files, view.state.schema).then((nodes) => insertNodes(view, nodes));
                return true;
            }
        }
    },
    appendTransaction: (transactions, previousState, state) => {
        if (entry.applying || !transactions.some((transaction) => transaction.docChanged)) {
            return null;
        }
        const previousSources = imageSources(previousState.doc);
        const foreign = new Set();
        const transaction = state.tr;
        state.doc.descendants((node, position) => {
            if (node.type.name !== imageType || previousSources.has(node.attrs.src)) {
                return true;
            }
            const { src } = node.attrs;
            const mapped = transaction.mapping.map(position);
            if (!entry.images) {
                transaction.delete(mapped, mapped + node.nodeSize);
            } else if (!isAppImage(src)) {
                foreign.add(src);
            } else if (appAddress(src) !== src) {
                transaction.setNodeMarkup(mapped, undefined, { ...node.attrs, src: appAddress(src) });
            }
            return false;
        });
        if (foreign.size > 0) {
            // Started once this transaction is applied, so the nodes are in the document the copies replace them in.
            queueMicrotask(() => foreign.forEach((src) => copyIntoApp(entry, src)));
        }
        return transaction.docChanged ? transaction : null;
    }
});

const markdownOf = (entry, doc) => {
    let markdown = entry.markdownByDoc.get(doc);
    if (markdown === undefined) {
        markdown = entry.serialize(doc).replace(trailingWhitespacePattern, '');
        entry.markdownByDoc.set(doc, markdown);
    }
    return markdown;
};

// Refuses an edit that would take the text past its length limit, and reports every other edit to Blazor as it happens.
const changePlugin = (entry) => new Milkdown.Plugin({
    filterTransaction: (transaction) => !transaction.docChanged || entry.applying || !entry.serialize || markdownOf(entry, transaction.doc).length <= entry.maxLength,
    view: () => ({
        update: (view, previousState) => {
            if (entry.applying || !entry.serialize || view.state.doc.eq(previousState.doc)) {
                return;
            }
            const markdown = markdownOf(entry, view.state.doc);
            if (markdown !== entry.markdown) {
                entry.markdown = markdown;
                entry.dotNetReference.invokeMethodAsync(entry.changedMethodName, markdown);
            }
        }
    })
});

const deleteKey = 'Delete';

// Delete on an empty line before a list, quote or table removes the line, where ProseMirror would otherwise lift the block's first line out of it (dropping its number or bullet).
const emptyLineDeletePlugin = () => new Milkdown.Plugin({
    props: {
        handleDOMEvents: {
            keydown: (view, event) => {
                const { $cursor } = view.state.selection;
                if (event.key !== deleteKey || event.shiftKey || event.ctrlKey || event.altKey || event.metaKey || !$cursor || $cursor.parent.content.size > 0) {
                    return false;
                }
                const container = $cursor.node(-1);
                const index = $cursor.index(-1);
                const next = container.maybeChild(index + 1);
                if (!next || next.isTextblock || !container.canReplace(index, index + 1)) {
                    return false;
                }
                event.preventDefault();
                // The caret maps to the nearest text position after the removed line, which is the start of the next block.
                view.dispatch(view.state.tr.delete($cursor.before(), $cursor.after()).scrollIntoView());
                return true;
            }
        }
    }
});

const isInside = (view, typeName) => {
    const { $from } = view.state.selection;
    for (let depth = $from.depth; depth > 0; depth--) {
        if ($from.node(depth).type.name === typeName) {
            return true;
        }
    }
    return false;
};

// The innermost list item of each line in the selection, by position.
const selectedListItems = (state) => {
    const items = new Map();
    const { from, to } = state.selection;
    state.doc.nodesBetween(from, to, (node, position) => {
        if (!node.isTextblock) {
            return true;
        }
        const $position = state.doc.resolve(position + 1);
        const item = $position.depth > 1 ? $position.node($position.depth - 1) : null;
        if (item?.type.name === nodeTypes.listItem) {
            items.set($position.before($position.depth - 1), item);
        }
        return false;
    });
    return items;
};

const setTaskState = (view, checked) => {
    const transaction = view.state.tr;
    selectedListItems(view.state).forEach((item, position) => transaction.setNodeMarkup(position, undefined, { ...item.attrs, checked }));
    view.dispatch(transaction);
};

const run = (editor, command, payload) => editor.action(Milkdown.callCommand(command.key, payload));

const callCommand = (command) => (editor) => run(editor, command);

// A list button takes lines out of a list of its own kind, and otherwise moves them into one, as one item per selected line.
const toggleList = (editor, view, listType) => {
    const otherListType = listType === nodeTypes.bulletList ? nodeTypes.orderedList : nodeTypes.bulletList;
    if (isInside(view, listType)) {
        return run(editor, Milkdown.liftListItemCommand);
    }
    while (isInside(view, otherListType) && run(editor, Milkdown.liftListItemCommand)) {
        // Lifts one level per pass until the lines are out of the other kind of list.
    }
    return Milkdown.wrapInList(view.state.schema.nodes[listType])(view.state, view.dispatch);
};

const toggleBulletList = (editor, view) => toggleList(editor, view, nodeTypes.bulletList);

const isTask = (view) => [...selectedListItems(view.state).values()].some((item) => item.attrs.checked !== null);

// Keyed by MarkdownVisualAction in MarkdownCommands.cs.
const actions = {
    Bold: callCommand(Milkdown.toggleStrongCommand),
    Italic: callCommand(Milkdown.toggleEmphasisCommand),
    Strikethrough: callCommand(Milkdown.toggleStrikethroughCommand),
    Highlight: callCommand(Milkdown.toggleHighlightCommand),
    InlineCode: callCommand(Milkdown.toggleInlineCodeCommand),
    Heading: (editor, view, linePrefix) => isInside(view, nodeTypes.heading)
        ? run(editor, Milkdown.turnIntoTextCommand)
        : run(editor, Milkdown.wrapInHeadingCommand, linePrefix.trim().length),
    BulletedList: (editor, view) => isInside(view, nodeTypes.bulletList) && isTask(view) ? setTaskState(view, null) : toggleBulletList(editor, view),
    NumberedList: (editor, view) => toggleList(editor, view, nodeTypes.orderedList),
    TaskList: (editor, view) => {
        if (isTask(view)) {
            return setTaskState(view, null);
        }
        if (!isInside(view, nodeTypes.bulletList)) {
            toggleBulletList(editor, view);
        }
        return setTaskState(view, false);
    },
    Outdent: callCommand(Milkdown.liftListItemCommand),
    Indent: callCommand(Milkdown.sinkListItemCommand),
    Quote: (editor, view) => isInside(view, nodeTypes.blockquote) ? Milkdown.lift(view.state, view.dispatch) : run(editor, Milkdown.wrapInBlockquoteCommand),
    // Links the selection, or placeholder text when nothing is selected, and opens the link box to type the address into.
    Link: (editor, view, linePrefix, placeholderText) => {
        let { from, to } = view.state.selection;
        if (from === to) {
            view.dispatch(view.state.tr.insertText(placeholderText, from));
            to = from + placeholderText.length;
        }
        editor.action((ctx) => ctx.get(Milkdown.linkTooltipAPI.key).addLink(from, to));
    }
};

const withEditor = async (elementId, use) => {
    const entry = editors.get(elementId);
    if (!entry) {
        return;
    }
    await entry.ready;
    if (editors.get(elementId) === entry) {
        use(entry);
    }
};

const viewOf = (entry) => entry.builder.editor.action((ctx) => ctx.get(Milkdown.editorViewCtx));

// The options carry placeholderText, maxLength, italicMarker, and images, which is null where the box does not allow images.
export function create(elementId, markdown, options, dotNetReference, changedMethodName) {
    const root = document.getElementById(elementId);
    if (!root || editors.has(elementId)) {
        return;
    }

    const entry = {
        elementId, markdown: markdown ?? '', maxLength: options.maxLength, images: options.images, dotNetReference, changedMethodName, applying: false, serialize: null, markdownByDoc: new WeakMap()
    };
    const builder = new Milkdown.CrepeBuilder({ root, defaultValue: entry.markdown });
    builder.editor.config(configure(entry, options.italicMarker)).use(Milkdown.highlight);
    builder.addFeature(Milkdown.listItem).addFeature(Milkdown.linkTooltip).addFeature(Milkdown.cursor).addFeature(Milkdown.placeholder, { text: options.placeholderText, mode: 'doc' });
    entry.builder = builder;
    entry.ready = builder.create().then(() => {
        entry.serialize = builder.editor.action((ctx) => ctx.get(Milkdown.serializerCtx));
        // The baseline is the editor's own rendering of the text, so a transaction that changes nothing visible (such as a click) is not reported as an edit.
        entry.markdown = markdownOf(entry, viewOf(entry).state.doc);
    });
    editors.set(elementId, entry);
}

// Replaces the text after Blazor changed it itself, without reporting it back as an edit.
export function setMarkdown(elementId, markdown) {
    return withEditor(elementId, (entry) => {
        entry.applying = true;
        try {
            entry.builder.editor.action(Milkdown.replaceAll(markdown ?? ''));
        } finally {
            entry.applying = false;
        }
        entry.markdown = markdownOf(entry, viewOf(entry).state.doc);
    });
}

export function apply(elementId, action, linePrefix, placeholderText) {
    return withEditor(elementId, (entry) => {
        const view = viewOf(entry);
        view.focus();
        actions[action]?.(entry.builder.editor, view, linePrefix ?? '', placeholderText ?? '');
    });
}

// Puts an image saved after the user picked it in place of the selection.
export function insertImage(elementId, src, alt) {
    return withEditor(elementId, (entry) => {
        const view = viewOf(entry);
        view.focus();
        insertNodes(view, [imageNode(view.state.schema, src, alt)]);
    });
}

export async function destroy(elementId) {
    const entry = editors.get(elementId);
    if (!entry) {
        return;
    }
    editors.delete(elementId);
    await entry.ready;
    await entry.builder.destroy();
}
