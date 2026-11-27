
#pragma once

#include "../Backend.h"
#include <list>

class GLRenderDevice;

class GLTexture : public Texture
{
public:
	GLTexture();
	~GLTexture();

	void Finalize();

	void Set2DImage(int width, int height, PixelFormat format) override;
	void SetCubeImage(int size, PixelFormat format) override;

	bool SetPixels(GLRenderDevice* device, const void* data);
	bool SetCubePixels(GLRenderDevice* device, CubeMapFace face, const void* data);

	bool IsCubeTexture() const { return mCubeTexture; }
	int GetWidth() const { return mWidth; }
	int GetHeight() const { return mHeight; }

	bool IsTextureCreated() const { return mTexture; }
	void Invalidate();

	GLuint GetTexture(GLRenderDevice* device);
	GLuint GetFramebuffer(GLRenderDevice* device, bool usedepthbuffer);
	GLuint GetPBO(GLRenderDevice* device);

	GLRenderDevice* Device = nullptr;
	std::list<GLTexture*>::iterator ItTexture;

private:
	static GLint ToInternalFormat(PixelFormat format);
	static GLenum ToDataFormat(PixelFormat format);
	static GLenum ToDataType(PixelFormat format);

	int mWidth = 0;
	int mHeight = 0;
	PixelFormat mFormat = {};
	bool mCubeTexture = false;
	GLuint mTexture = 0;
	GLuint mFramebuffer = 0;
	GLuint mDepthRenderbuffer = 0;
	GLuint mPBO = 0;
};
