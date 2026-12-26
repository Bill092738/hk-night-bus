# Pictures drawn by a model

What is seen through lit windows (`rooms.json`), behind the glass of the
smaller shops (`shops.json`, `shops_signs.json`) and on the adverts of the bus shelters
(`ads.json`, `ads_loud.json`), along the sides of the buses (`bus_ads.json`),
the old enamel under the direction signs (`plates.json`), the covers in the
taxi (`taxi.json`) and the goods and posters inside the shops (`goods.json`,
used by `scripts/make_shop_textures.py`). `pictures/` holds the ones that were chosen,
`pictures.json` the model, seed and words behind each of them.

The pictures are made on one's own computer with
[ComfyUI](https://github.com/Comfy-Org/ComfyUI) and two models, both under
Apache 2.0 and neither included here:

| Model | Used for |
|---|---|
| [Z-Image-Turbo](https://huggingface.co/Tongyi-MAI/Z-Image-Turbo) | every picture but the plates |
| [FLUX.2 klein 4B](https://huggingface.co/black-forest-labs/FLUX.2-klein-4B) | changing a picture: the singer's background, and turning flat rectangles into worn signs |

Each list is an array of jobs: `name`, `prompt`, `size`, `seed`, and `n` for
how many to draw. `scripts/make_pictures.py` puts the chosen pictures together
as `rooms.jpg`, `shopfronts.jpg` and `ads.jpg`, and sets all the lettering.

## Licence

CC0: use them for anything. In some countries nobody holds a copyright in a
picture made from a prompt alone, so none is claimed. The finished adverts,
with their lettering and layout, are CC BY 4.0 like the project's other work.

## Adding or changing one

1. Describe only what should be there. "No people" brings people, "the camera
   stands" brings a tripod, "poster" brings a white border.
2. Leave the words to the script. Models write nonsense, and real letters
   stay sharp. Asked to age a finished sign, FLUX.2 klein dropped letters and
   misspelt others; an empty plate with the words set on top works.
3. Look at it closely for anything like a real brand, a known character or a
   known face. The people are invented; do not ask for anyone real.
4. Rooms and shops: straight on to the far wall, with one vanishing point in
   the middle, or the walls will not meet the picture. The year is about 2005.
5. For a person or thing to be cut out, a plain background in a colour that is
   not in the subject; pure green is best.
6. Save it as `pictures/NAME.jpg`, add its data to `pictures.json`, run
   `scripts/build_assets.sh signs` and look at it in the game.
